using HasaLab.Core.Enums;
using HasaLab.Core.Models;

namespace HasaLab.Judge.Toolchains;

public sealed record HealthCheckResult(LanguageId Language, bool Passed, string Detail, long CompileAndRunMs);

/// <summary>
/// Settings → Toolchains → Test all (§4.1 rule 5): compiles and runs "Hello, World!" in every language.
/// </summary>
public sealed class ToolchainHealthCheck(JudgeEngine engine)
{
    public const string ExpectedOutput = "Hello, World!";

    public static IReadOnlyDictionary<LanguageId, string> HelloWorld { get; } = new Dictionary<LanguageId, string>
    {
        [LanguageId.C] = """
            #include <stdio.h>
            int main(void) { printf("Hello, World!\n"); return 0; }
            """,
        [LanguageId.Cpp] = """
            #include <iostream>
            int main() { std::cout << "Hello, World!" << std::endl; return 0; }
            """,
        [LanguageId.CSharp] = """
            Console.WriteLine("Hello, World!");
            """,
        [LanguageId.Java] = """
            public class Main {
                public static void main(String[] args) { System.out.println("Hello, World!"); }
            }
            """,
        [LanguageId.Python] = """
            print("Hello, World!")
            """,
        [LanguageId.Php] = """
            <?php
            echo "Hello, World!\n";
            """,
        [LanguageId.JavaScript] = """
            console.log("Hello, World!");
            """,
    };

    public async Task<HealthCheckResult> CheckAsync(LanguageId language, CancellationToken ct = default)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        var result = await engine.JudgeAsync(new JudgeRequest(
            language, HelloWorld[language], [new TestCaseSpec(1, "", ExpectedOutput)], BaseTimeLimitMs: 2000), ct);
        started.Stop();

        var detail = result.Verdict switch
        {
            Verdict.Accepted => $"OK ({result.MaxRuntimeMs} ms run)",
            Verdict.CompileError or Verdict.SystemError => result.CompileOutput,
            _ => $"{result.Verdict}: {result.Results.FirstOrDefault()?.Stderr}".Trim(),
        };
        return new HealthCheckResult(language, result.Accepted, detail, started.ElapsedMilliseconds);
    }

    public async Task<IReadOnlyList<HealthCheckResult>> CheckAllAsync(CancellationToken ct = default)
    {
        var results = new List<HealthCheckResult>();
        foreach (var language in HelloWorld.Keys) results.Add(await CheckAsync(language, ct));
        return results;
    }
}
