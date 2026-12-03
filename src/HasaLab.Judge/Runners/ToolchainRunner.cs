using System.Text;
using HasaLab.Core.Abstractions;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Models;
using HasaLab.Judge.Sandbox;
using HasaLab.Judge.Toolchains;

namespace HasaLab.Judge.Runners;

/// <summary>
/// Base for languages driven by a bundled executable (§4.1). Subclasses supply defaults; the
/// <c>toolchains.json</c> entry can override executable paths and arguments.
/// </summary>
public abstract class ToolchainRunner(ToolchainLocator toolchains, JudgeOptions options, LanguageId language) : ILanguageRunner
{
    protected ToolchainLocator Toolchains { get; } = toolchains;
    protected JudgeOptions Options { get; } = options;
    protected LanguageInfo Info { get; } = LanguageInfo.Get(language);
    protected ToolchainEntry? Entry => Toolchains.GetEntry(Language);

    public LanguageId Language { get; } = language;

    /// <summary>False for interpreted languages with no syntax-check step.</summary>
    protected virtual bool HasCompileStep => true;
    protected abstract string DefaultCompileArgs { get; }
    protected abstract string DefaultRunArgs { get; }

    /// <summary>Extra committed memory the runtime itself needs on top of the problem's limit (JVM, V8, CLR).</summary>
    protected virtual int RuntimeMemoryOverheadMb => 0;

    /// <summary>stderr fragments meaning the runtime ran out of memory, e.g. <c>java.lang.OutOfMemoryError</c>.</summary>
    protected virtual string[] OutOfMemoryMarkers => [];

    protected virtual string? CompileExecutable => Toolchains.GetCompileExecutable(Language);
    protected virtual string? RunExecutable(string workDir) => Toolchains.GetRunExecutable(Language);

    public virtual bool IsAvailable =>
        (!HasCompileStep || File.Exists(CompileExecutable)) && File.Exists(Toolchains.GetRunExecutable(Language));

    public virtual async Task<CompileResult> CompileAsync(string sourceCode, string workDir, CancellationToken ct = default)
    {
        await File.WriteAllTextAsync(Path.Combine(workDir, Info.SourceFileName), sourceCode, Utf8NoBom, ct).ConfigureAwait(false);
        if (!HasCompileStep) return CompileResult.NotNeeded;

        var exe = CompileExecutable ?? throw new InvalidOperationException($"No compiler configured for {Info.Name}.");
        var spec = new ProcessSpec(exe, Entry?.CompileArgs ?? DefaultCompileArgs, workDir, BuildEnvironment(exe, workDir));
        var outcome = await SandboxedProcess.RunAsync(spec, "", new SandboxOptions
        {
            WallClockLimitMs = Options.CompileTimeoutMs,
            Job = new JobLimits { RestrictUi = true },   // compilers spawn child processes: no SingleProcess
            OutputLimitChars = Options.OutputLimitChars,
        }, ct).ConfigureAwait(false);

        if (outcome.WallClockExceeded)
            return new CompileResult(false, $"Compilation timed out after {Options.CompileTimeoutMs / 1000} s.", outcome.WallTimeMs);

        var output = CleanCompilerOutput(Join(outcome.Stderr, outcome.Stdout), workDir);
        return new CompileResult(outcome.ExitCode == 0, outcome.ExitCode == 0 ? "" : output, outcome.WallTimeMs);
    }

    public virtual async Task<ExecutionResult> ExecuteAsync(string workDir, string stdin, ExecutionLimits limits, CancellationToken ct = default)
    {
        var exe = RunExecutable(workDir) ?? throw new InvalidOperationException($"No runtime configured for {Info.Name}.");
        var memoryLimitBytes = (long)(limits.MemoryLimitMb + RuntimeMemoryOverheadMb) * 1024 * 1024;
        var spec = new ProcessSpec(exe, Entry?.RunArgs ?? DefaultRunArgs, workDir, BuildEnvironment(exe, workDir));

        var outcome = await SandboxedProcess.RunAsync(spec, stdin, new SandboxOptions
        {
            WallClockLimitMs = limits.WallClockLimitMs,
            OutputLimitChars = limits.OutputLimitBytes,
            Job = new JobLimits
            {
                CpuTimeLimitMs = limits.TimeLimitMs + 50,   // the job kills it; TLE is decided below
                MemoryLimitBytes = memoryLimitBytes,
                SingleProcess = true,
                RestrictUi = true,
            },
        }, ct).ConfigureAwait(false);

        var status = Classify(outcome, limits, memoryLimitBytes);
        return new ExecutionResult(status, outcome.Stdout, CleanCompilerOutput(outcome.Stderr, workDir),
            outcome.ExitCode, outcome.WallTimeMs, outcome.UserCpuTimeMs, outcome.PeakMemoryBytes / 1024);
    }

    private ExecutionStatus Classify(ProcessOutcome o, ExecutionLimits limits, long memoryLimitBytes)
    {
        if (o.OutputLimitExceeded) return ExecutionStatus.OutputLimitExceeded;
        if (o.WallClockExceeded || o.UserCpuTimeMs > limits.TimeLimitMs) return ExecutionStatus.TimeLimitExceeded;
        if (o.ExitCode == 0) return ExecutionStatus.Completed;

        var hitMemoryCap = o.PeakMemoryBytes >= memoryLimitBytes - 2 * 1024 * 1024;
        var runtimeSaidOom = OutOfMemoryMarkers.Any(m => o.Stderr.Contains(m, StringComparison.Ordinal));
        return hitMemoryCap || runtimeSaidOom ? ExecutionStatus.MemoryLimitExceeded : ExecutionStatus.RuntimeError;
    }

    /// <summary>
    /// The minimal environment for a toolchain process: PATH holds only the toolchain's own folder (§4.1),
    /// and TEMP points into the sandbox folder.
    /// </summary>
    protected virtual Dictionary<string, string> BuildEnvironment(string executable, string workDir)
    {
        var systemRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["SystemRoot"] = systemRoot,
            ["windir"] = systemRoot,
            ["PATH"] = Path.GetDirectoryName(executable) ?? workDir,
            ["TEMP"] = workDir,
            ["TMP"] = workDir,
        };
    }

    /// <summary>Removes the sandbox folder path so messages read <c>main.c:3:5: error …</c>.</summary>
    protected static string CleanCompilerOutput(string output, string workDir)
    {
        if (output.Length == 0) return output;
        var dir = Path.TrimEndingDirectorySeparator(workDir);
        return output
            .Replace(dir + Path.DirectorySeparatorChar, "", StringComparison.OrdinalIgnoreCase)
            .Replace(dir.Replace('\\', '/') + "/", "", StringComparison.OrdinalIgnoreCase)
            .Replace("\r\n", "\n")
            .TrimEnd();
    }

    private static string Join(string a, string b) =>
        a.Length == 0 ? b : b.Length == 0 ? a : a.TrimEnd() + "\n" + b;

    protected static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
}
