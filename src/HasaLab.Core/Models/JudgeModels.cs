using HasaLab.Core.Enums;

namespace HasaLab.Core.Models;

/// <summary>A test case as the judge sees it (language-independent I/O, §14.2 TestCase).</summary>
/// <param name="ExpectedOutput">
/// Null = run-only (e.g. the student's Custom Input): the output is captured but not compared,
/// and the case doesn't count toward the score.
/// </param>
public sealed record TestCaseSpec(
    int Id,
    string Input,
    string? ExpectedOutput,
    CompareMode CompareMode = CompareMode.IgnoreTrailingWhitespace,
    double? FloatEpsilon = null,
    int Weight = 1,
    bool IsSample = false);

public sealed record JudgeRequest(
    LanguageId Language,
    string SourceCode,
    IReadOnlyList<TestCaseSpec> TestCases,
    int BaseTimeLimitMs = 1000,
    int MemoryLimitMb = 256,
    decimal Points = 100m);

public sealed record TestCaseResult(
    int TestCaseId,
    Verdict Verdict,
    long RuntimeMs,
    long MemoryKb,
    string ActualOutput,
    string Stderr,
    int ExitCode);

public sealed record JudgeResult(
    Verdict Verdict,
    decimal Score,
    int PassedCount,
    int TotalCount,
    string CompileOutput,
    IReadOnlyList<TestCaseResult> Results,
    long MaxRuntimeMs)
{
    public bool Accepted => Verdict == Verdict.Accepted;

    public static JudgeResult CompileError(string output, int totalCount) =>
        new(Verdict.CompileError, 0m, 0, totalCount, output, [], 0);

    /// <summary>A fill-in answer broke its blank's rule (§6.2): no test is run and the score is 0.</summary>
    public static JudgeResult BlankRuleFailed(string message, int totalCount) =>
        new(Verdict.BlankRuleFailed, 0m, 0, totalCount, message, [], 0);

    public static JudgeResult SystemError(string message, int totalCount) =>
        new(Verdict.SystemError, 0m, 0, totalCount, message, [], 0);
}
