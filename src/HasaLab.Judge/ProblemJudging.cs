using HasaLab.Core.Content;
using HasaLab.Core.Enums;
using HasaLab.Core.Models;
using HasaLab.Judge.Assembly;

namespace HasaLab.Judge;

/// <summary>Turns a problem from the bank plus a student's code into a judge request.</summary>
public static class ProblemJudging
{
    /// <param name="samplesOnly">True for the student's ▶ Run; false for official judging (hidden tests too).</param>
    /// <param name="customInput">Extra run-only input from the student's Custom Input box.</param>
    public static JudgeRequest BuildRequest(
        ProblemPackage problem, LanguageId language, string studentCode, bool samplesOnly, string? customInput = null)
    {
        if (!problem.Languages.TryGetValue(language, out var content))
            throw new InvalidOperationException($"Problem {problem.Id} is not offered in {language}.");

        var source = SourceAssembler.Assemble(language, studentCode, content.Harness).Code;
        var tests = problem.ToTestSpecs(samplesOnly).ToList();
        if (customInput is not null)
            tests.Add(new TestCaseSpec(-1, customInput.EndsWith('\n') ? customInput : customInput + "\n", ExpectedOutput: null));

        return new JudgeRequest(language, source, tests, problem.TimeLimitMs, problem.MemoryLimitMb, Points: 100m);
    }

    /// <summary>Runs the reference solution against every test case (FR-T-06).</summary>
    public static Task<JudgeResult> ValidateAsync(JudgeEngine engine, ProblemPackage problem, LanguageId language, CancellationToken ct = default)
    {
        var solution = problem.Languages[language].Solution
                       ?? throw new InvalidOperationException($"Problem {problem.Id} has no {language} reference solution.");
        return engine.JudgeAsync(BuildRequest(problem, language, solution, samplesOnly: false), ct);
    }
}
