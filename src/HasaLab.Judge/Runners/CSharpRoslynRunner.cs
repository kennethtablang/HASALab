using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using HasaLab.Core.Enums;
using HasaLab.Core.Models;
using HasaLab.Judge.Toolchains;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace HasaLab.Judge.Runners;

/// <summary>
/// C# compiled in-process with Roslyn (§4 design note: well under a second, no .NET SDK needed),
/// then run with the bundled portable runtime: <c>toolchains\dotnet\dotnet.exe main.dll</c>.
/// Student code is compiled against the exact framework assemblies of that runtime.
/// </summary>
public sealed class CSharpRoslynRunner(ToolchainLocator toolchains, JudgeOptions options)
    : ToolchainRunner(toolchains, options, LanguageId.CSharp)
{
    // Same implicit usings as a `dotnet new console` app, minus System.Net.Http (no network in the sandbox).
    private const string GlobalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);
    private static readonly ConcurrentDictionary<string, MetadataReference[]> ReferenceCache = new(StringComparer.OrdinalIgnoreCase);

    protected override string DefaultCompileArgs => "";
    protected override string DefaultRunArgs => "main.dll";
    protected override int RuntimeMemoryOverheadMb => 128;
    protected override string[] OutOfMemoryMarkers => ["System.OutOfMemoryException"];

    public override bool IsAvailable => FrameworkDirectory is not null;

    /// <summary><c>dotnet\shared\Microsoft.NETCore.App\{version}</c> of the bundled runtime.</summary>
    private string? FrameworkDirectory
    {
        get
        {
            var dotnet = Toolchains.GetRunExecutable(Language);
            if (dotnet is null || !File.Exists(dotnet)) return null;
            var shared = Path.Combine(Path.GetDirectoryName(dotnet)!, "shared", "Microsoft.NETCore.App");
            if (!Directory.Exists(shared)) return null;

            var wanted = Entry?.Version is { } v ? Path.Combine(shared, v) : null;
            if (wanted is not null && Directory.Exists(wanted)) return wanted;
            return Directory.GetDirectories(shared)
                .OrderByDescending(d => Version.TryParse(Path.GetFileName(d).Split('-')[0], out var ver) ? ver : new Version())
                .FirstOrDefault();
        }
    }

    /// <summary>Pays Roslyn's one-time JIT and reference-loading cost before the first student runs code.</summary>
    public Task WarmUpAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        if (FrameworkDirectory is { } fx)
            CreateCompilation("System.Console.WriteLine(1);", GetReferences(fx)).GetDiagnostics(ct);
    }, ct);

    public override async Task<CompileResult> CompileAsync(string sourceCode, string workDir, CancellationToken ct = default)
    {
        await File.WriteAllTextAsync(Path.Combine(workDir, Info.SourceFileName), sourceCode, Utf8NoBom, ct).ConfigureAwait(false);
        var fx = FrameworkDirectory ?? throw new InvalidOperationException("The bundled .NET runtime was not found.");

        var sw = Stopwatch.StartNew();
        var result = await Task.Run(() =>
        {
            var compilation = CreateCompilation(sourceCode, GetReferences(fx));
            using var dll = File.Create(Path.Combine(workDir, "main.dll"));
            return compilation.Emit(dll, cancellationToken: ct);
        }, ct).ConfigureAwait(false);
        sw.Stop();

        if (!result.Success)
        {
            var errors = result.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => d.ToString());   // main.cs(5,13): error CS1002: ; expected
            return new CompileResult(false, string.Join('\n', errors), sw.ElapsedMilliseconds);
        }

        var version = Path.GetFileName(fx);
        await File.WriteAllTextAsync(Path.Combine(workDir, "main.runtimeconfig.json"), $$"""
            {
              "runtimeOptions": {
                "tfm": "net{{version.Split('.')[0]}}.0",
                "framework": { "name": "Microsoft.NETCore.App", "version": "{{version}}" },
                "configProperties": {
                  "System.GC.Server": false,
                  "System.Globalization.Invariant": true
                }
              }
            }
            """, ct).ConfigureAwait(false);

        return new CompileResult(true, "", sw.ElapsedMilliseconds);
    }

    private static CSharpCompilation CreateCompilation(string source, MetadataReference[] references) =>
        CSharpCompilation.Create(
            "main",
            [
                CSharpSyntaxTree.ParseText(source, ParseOptions, path: "main.cs"),
                CSharpSyntaxTree.ParseText(GlobalUsings, ParseOptions, path: "GlobalUsings.g.cs"),
            ],
            references,
            new CSharpCompilationOptions(
                OutputKind.ConsoleApplication,
                optimizationLevel: OptimizationLevel.Release,
                nullableContextOptions: NullableContextOptions.Disable,
                allowUnsafe: false));

    private static MetadataReference[] GetReferences(string frameworkDirectory) =>
        ReferenceCache.GetOrAdd(frameworkDirectory, dir =>
            Directory.EnumerateFiles(dir, "*.dll")
                .Where(IsManagedAssembly)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
                .ToArray());

    private static bool IsManagedAssembly(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            return pe.HasMetadata;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    protected override Dictionary<string, string> BuildEnvironment(string executable, string workDir)
    {
        var env = base.BuildEnvironment(executable, workDir);
        env["DOTNET_ROOT"] = Path.GetDirectoryName(executable)!;
        env["DOTNET_NOLOGO"] = "1";
        env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        env["DOTNET_EnableDiagnostics"] = "0";   // no debugger/profiler/diagnostic IPC from student code
        return env;
    }
}
