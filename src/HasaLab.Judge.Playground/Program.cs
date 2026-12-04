// HASA Judge Playground (§12.9 step 4): manual testing of the built-in compiler without any UI.
//
//   hasa-judge check                                   Hello, World! in all 7 languages + integrity check
//   hasa-judge run <file> [--lang Java] [--stdin <file>] [--time 2000]
//   hasa-judge gen [filter] [--force] [--content <dir>]   write missing tests/*.out from the reference solution
//   hasa-judge validate [filter] [--content <dir>]        run every reference solution in every language (FR-T-06)
//   hasa-judge docs [--content <dir>] [--out <file>]      write docs/Curriculum.md
//   hasa-judge db init|import|status [--db <connection string>] [--content <dir>]
//                                                      create/upgrade HasaLabDb (§14) and load the problem bank
//   hasa-judge hub [--db <cs>] [--lab <name>] [--port 5080] [--local] [--teacher <username>]
//                                                      run HASA Hub alone (until HASA Console embeds it); type 'help'
//                                                      in its console for teacher commands (start, lock, say, end, approve)
//   hasa-judge hub teacher <username> <password> [--name <full name>]   create the first teacher account
//   hasa-judge hub section <teacher username> <code> <course> <school year> <term>   create a section, print its enrollment code
//   hasa-judge hub classlist <teacher username> <section code> <file.csv>               import the registrar's class list
//
// The language is inferred from the file extension unless --lang is given.

using HasaLab.Core.Languages;
using HasaLab.Core.Models;
using HasaLab.Judge;
using HasaLab.Judge.Runners;
using HasaLab.Judge.Toolchains;

var toolchains = ToolchainLocator.Load();
var options = new JudgeOptions();
var engine = new JudgeEngine(new RunnerFactory(toolchains, options), options);

Console.OutputEncoding = System.Text.Encoding.UTF8;

switch (args.FirstOrDefault()?.ToLowerInvariant())
{
    case "check":
        return await CheckAsync();
    case "run" when args.Length >= 2:
        return await RunAsync(args[1], args.Skip(2).ToArray());
    case "gen":
        return await ProblemBankCommands.GenerateOutputsAsync(engine, ContentRoot(), Filter(), args.Contains("--force"));
    case "validate":
        return await ProblemBankCommands.ValidateAsync(engine, ContentRoot(), Filter());
    case "docs":
    {
        var root = ContentRoot();
        return ProblemBankCommands.WriteDocs(root, Option("--out") ?? Path.Combine(root, "..", "docs", "Curriculum.md"));
    }
    case "db":
        return await DatabaseCommands.RunAsync(args.ElementAtOrDefault(1), Option("--db"), Option("--content"));
    case "hub":
        return await HubCommands.RunAsync(Positional(), Option("--db"), Option("--lab"), Option("--port"), Option("--name"), Option("--teacher"), args.Contains("--local"));
    default:
        Console.WriteLine("usage: hasa-judge check");
        Console.WriteLine("       hasa-judge run <file> [--lang <name>] [--stdin <file>] [--time <ms>]");
        Console.WriteLine("       hasa-judge gen|validate [filter] [--content <dir>]");
        Console.WriteLine("       hasa-judge docs [--content <dir>] [--out <file>]");
        Console.WriteLine("       hasa-judge db init|import|status [--db <connection string>] [--content <dir>]");
        Console.WriteLine(HubCommands.Usage.Replace("usage: ", "       "));
        return 2;
}

// Arguments after the command, without --options and their values.
string[] Positional()
{
    var list = new List<string>();
    for (var i = 1; i < args.Length; i++)
    {
        if (args[i] == "--local") continue;
        if (args[i].StartsWith("--")) i++;
        else list.Add(args[i]);
    }
    return [.. list];
}

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

string ContentRoot() => ProblemBankCommands.RequireRoot(Option("--content"));

// First positional argument after the command that isn't an option or an option's value.
string? Filter() => args.Skip(1)
    .Where((a, i) => !a.StartsWith("--") && (i == 0 || args[i] is not ("--content" or "--out")))
    .FirstOrDefault();

async Task<int> CheckAsync()
{
    Console.WriteLine($"Toolchains: {toolchains.RootDirectory}");

    var tampered = toolchains.VerifyIntegrity();
    Console.WriteLine(tampered.Count == 0 ? "Integrity:  all SHA-256 hashes match" : "Integrity:  MISMATCH");
    foreach (var path in tampered) Console.WriteLine($"  ✗ {path}");
    Console.WriteLine();

    if (engine.Runners.Get(HasaLab.Core.Enums.LanguageId.CSharp) is CSharpRoslynRunner cs) await cs.WarmUpAsync();

    var failures = 0;
    foreach (var language in LanguageInfo.All)
    {
        var r = await new ToolchainHealthCheck(engine).CheckAsync(language.Id);
        if (!r.Passed) failures++;
        Console.WriteLine($"  {(r.Passed ? "✅" : "❌")} {language.Name,-11} {r.CompileAndRunMs,6} ms   {r.Detail}");
    }
    return failures == 0 && tampered.Count == 0 ? 0 : 1;
}

async Task<int> RunAsync(string file, string[] rest)
{
    string? Opt(string name)
    {
        var i = Array.IndexOf(rest, name);
        return i >= 0 && i + 1 < rest.Length ? rest[i + 1] : null;
    }

    var language = Opt("--lang") is { } name
        ? LanguageInfo.FindByName(name) ?? throw new ArgumentException($"Unknown language '{name}'.")
        : LanguageInfo.FindByExtension(Path.GetExtension(file)) ?? throw new ArgumentException("Can't infer the language; pass --lang.");

    var stdin = Opt("--stdin") is { } stdinFile ? await File.ReadAllTextAsync(stdinFile)
        : Console.IsInputRedirected ? await Console.In.ReadToEndAsync()
        : "";
    var time = int.TryParse(Opt("--time"), out var t) ? t : 2000;

    var result = await engine.RunAsync(new RunRequest(language.Id, await File.ReadAllTextAsync(file), stdin, time));

    if (!result.Compiled)
    {
        Console.Error.WriteLine("── Compile error ──");
        Console.Error.WriteLine(result.CompileOutput);
        return 1;
    }

    Console.Write(result.Stdout);
    if (result.Stderr.Length > 0)
    {
        Console.Error.WriteLine("── stderr ──");
        Console.Error.WriteLine(result.Stderr);
    }
    Console.Error.WriteLine($"── {result.Status} · exit {result.ExitCode} · {result.RuntimeMs} ms ({language.Name}, limit {language.ScaleTimeLimit(time)} ms) ──");
    return result.Status == ExecutionStatus.Completed ? result.ExitCode : 1;
}
