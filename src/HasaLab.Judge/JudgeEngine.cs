using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Models;
using HasaLab.Judge.Comparers;

namespace HasaLab.Judge;

/// <summary>
/// Compile once, run every test case, compare, score (§13.1 steps 2–5). Used by the official judge
/// on the teacher PC and by the local Run on the student PC: the same code path for both (§4.1 rule 2).
/// </summary>
public sealed class JudgeEngine(RunnerFactory runners, JudgeOptions options)
{
    public RunnerFactory Runners { get; } = runners;

    public async Task<JudgeResult> JudgeAsync(JudgeRequest request, CancellationToken ct = default)
    {
        var scored = request.TestCases.Where(t => t.ExpectedOutput is not null).ToList();
        if (request.TestCases.Count == 0)
            return JudgeResult.SystemError("The problem has no test cases.", 0);

        var runner = Runners.Get(request.Language);
        var info = LanguageInfo.Get(request.Language);
        if (!runner.IsAvailable)
            return JudgeResult.SystemError($"The built-in {info.Name} compiler is not installed on this PC.", scored.Count);

        using var work = WorkFolder.Create(options.SandboxRoot);

        var compile = await runner.CompileAsync(request.SourceCode, work.Path, ct).ConfigureAwait(false);
        if (!compile.Success) return JudgeResult.CompileError(compile.Output, scored.Count);

        var limits = new ExecutionLimits(
            info.ScaleTimeLimit(request.BaseTimeLimitMs), request.MemoryLimitMb, options.OutputLimitChars);

        var results = new List<TestCaseResult>(request.TestCases.Count);
        foreach (var test in request.TestCases)
        {
            ct.ThrowIfCancellationRequested();
            var exec = await runner.ExecuteAsync(work.Path, test.Input, limits, ct).ConfigureAwait(false);
            results.Add(new TestCaseResult(
                test.Id, VerdictFor(exec, test), exec.RuntimeMs, exec.PeakMemoryKb, exec.Stdout, exec.Stderr, exec.ExitCode));
        }

        return Summarize(request, results, compile.Output);
    }

    /// <summary>One run with a single stdin and nothing to compare against.</summary>
    public async Task<RunResult> RunAsync(RunRequest request, CancellationToken ct = default)
    {
        var result = await JudgeAsync(new JudgeRequest(
            request.Language, request.SourceCode, [new TestCaseSpec(0, request.Stdin, ExpectedOutput: null)],
            request.BaseTimeLimitMs, request.MemoryLimitMb), ct).ConfigureAwait(false);

        if (result.Verdict is Verdict.CompileError or Verdict.SystemError)
            return new RunResult(false, result.CompileOutput, "", "", -1, 0, ExecutionStatus.Completed);

        var r = result.Results[0];
        return new RunResult(true, "", r.ActualOutput, r.Stderr, r.ExitCode, r.RuntimeMs, StatusFor(r.Verdict));
    }

    private static Verdict VerdictFor(ExecutionResult exec, TestCaseSpec test) => exec.Status switch
    {
        ExecutionStatus.TimeLimitExceeded => Verdict.TimeLimitExceeded,
        ExecutionStatus.MemoryLimitExceeded => Verdict.MemoryLimitExceeded,
        ExecutionStatus.OutputLimitExceeded => Verdict.OutputLimitExceeded,
        ExecutionStatus.RuntimeError => Verdict.RuntimeError,
        _ when test.ExpectedOutput is null => Verdict.Accepted,
        _ => OutputComparer.For(test.CompareMode, test.FloatEpsilon).Matches(test.ExpectedOutput, exec.Stdout)
            ? Verdict.Accepted
            : Verdict.WrongAnswer,
    };

    private static ExecutionStatus StatusFor(Verdict v) => v switch
    {
        Verdict.TimeLimitExceeded => ExecutionStatus.TimeLimitExceeded,
        Verdict.MemoryLimitExceeded => ExecutionStatus.MemoryLimitExceeded,
        Verdict.OutputLimitExceeded => ExecutionStatus.OutputLimitExceeded,
        Verdict.RuntimeError => ExecutionStatus.RuntimeError,
        _ => ExecutionStatus.Completed,
    };

    /// <summary>
    /// Score = Σ weight of passed cases ÷ Σ weights × points (§13.1 step 5). The overall verdict is the
    /// first failing scored case in test order, or Accepted when all pass.
    /// </summary>
    private static JudgeResult Summarize(JudgeRequest request, List<TestCaseResult> results, string compileOutput)
    {
        var byId = request.TestCases.Zip(results).Where(p => p.First.ExpectedOutput is not null).ToList();
        var totalWeight = byId.Sum(p => Math.Max(0, p.First.Weight));
        var passedWeight = byId.Where(p => p.Second.Verdict == Verdict.Accepted).Sum(p => Math.Max(0, p.First.Weight));
        var passed = byId.Count(p => p.Second.Verdict == Verdict.Accepted);

        var firstFailure = byId.Select(p => p.Second.Verdict).FirstOrDefault(v => v != Verdict.Accepted, Verdict.Accepted);
        // Run-only cases still surface crashes and time-outs.
        if (byId.Count == 0)
            firstFailure = results.Select(r => r.Verdict).FirstOrDefault(v => v != Verdict.Accepted, Verdict.Accepted);

        var score = totalWeight == 0 ? 0m : Math.Round(request.Points * passedWeight / totalWeight, 2);
        return new JudgeResult(firstFailure, score, passed, byId.Count, compileOutput, results,
            results.Count == 0 ? 0 : results.Max(r => r.RuntimeMs));
    }

    /// <summary>A fresh sandbox folder that is deleted afterwards (§13.5).</summary>
    private sealed class WorkFolder : IDisposable
    {
        public string Path { get; }
        private WorkFolder(string path) => Path = path;

        public static WorkFolder Create(string root)
        {
            var path = System.IO.Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return new WorkFolder(path);
        }

        public void Dispose()
        {
            // Antivirus scanners briefly lock a freshly written main.exe; retry a few times, then give up quietly.
            for (var attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
                    return;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(50 * (attempt + 1));
                }
            }
        }
    }
}
