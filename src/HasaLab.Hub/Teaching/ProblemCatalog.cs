using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Models;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Judge;
using HasaLab.Judge.Assembly;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>A problem in the bank, as listed in HASA Console (FR-T-03).</summary>
public sealed record ProblemSummary(
    int ProblemId,
    string Code,
    string Title,
    byte Module,
    string TopicCode,
    string TopicTitle,
    DifficultyLevel Difficulty,
    string DifficultyName,
    string DifficultyColor,
    decimal DefaultPoints,
    ProblemType Type,
    IReadOnlyList<LanguageId> Languages,
    int TestCount,
    int SampleCount,
    bool IsPublished,
    bool IsBundled = true,
    string? Author = null,
    int? AuthorId = null)
{
    /// <summary>"Draft", "Bank" or the author's name, for lists.</summary>
    public string Origin => IsBundled ? "HASA problem bank" : Author is null ? "Teacher-made" : $"By {Author}";
}

/// <summary>A test case as the teacher sees it: hidden tests included (FR-T-05).</summary>
public sealed record TestCaseView(int TestCaseId, string? Name, bool IsSample, int Weight, CompareMode CompareMode, string Input, string? ExpectedOutput);

public sealed record ProblemDetail(
    ProblemSummary Summary,
    string StatementMarkdown,
    int TimeLimitMs,
    int MemoryLimitMb,
    IReadOnlyList<TestCaseView> Tests,
    IReadOnlyList<LanguageId> LanguagesWithReference);

public enum ValidationOutcome { Passed, Failed, NoReference, CompilerMissing }

public sealed record LanguageValidation(LanguageId Language, ValidationOutcome Outcome, Verdict? Verdict, int Passed, int Total,
    long MaxRuntimeMs, string? Detail);

/// <summary>FR-T-06: every reference solution judged against every test.</summary>
public sealed record ProblemValidation(int ProblemId, IReadOnlyList<LanguageValidation> Languages)
{
    /// <summary>At least one reference solution ran, and every one that ran was accepted.</summary>
    public bool IsValid => Languages.Any(l => l.Outcome == ValidationOutcome.Passed) && Languages.All(l => l.Outcome != ValidationOutcome.Failed);
}

/// <summary>The problem bank as HASA Console browses it, and problem validation (FR-T-03, FR-T-06).</summary>
public sealed class ProblemCatalog(HasaLabDbContext db, JudgeService judge, RunnerFactory runners)
{
    public async Task<List<ProblemSummary>> ListAsync(CancellationToken ct = default)
    {
        var rows = await db.Problems
            .OrderBy(p => p.Topic.Module).ThenBy(p => p.DifficultyId).ThenBy(p => p.ExternalKey).ThenBy(p => p.ProblemId)
            .Select(p => new
            {
                p.ProblemId, p.ExternalKey, p.Title, p.Topic.Module, TopicCode = p.Topic.Code, TopicTitle = p.Topic.Title, p.DifficultyId,
                DifficultyName = p.Difficulty.Name, p.Difficulty.ColorHex, p.Difficulty.DefaultPoints, p.ProblemType, p.IsPublished,
                Author = p.Author == null ? null : p.Author.FullName, p.CreatedBy,
                Languages = p.Languages.Select(l => l.LanguageId).ToList(),
                Tests = p.TestCases.Count(t => t.ExpectedOutput != null),
                Samples = p.TestCases.Count(t => t.IsSample),
            })
            .AsSplitQuery()
            .ToListAsync(ct);
        return rows.Select(r => new ProblemSummary(r.ProblemId, CodeOf(r.ExternalKey, r.ProblemId), r.Title, r.Module, r.TopicCode, r.TopicTitle,
            r.DifficultyId, r.DifficultyName, r.ColorHex, r.DefaultPoints, r.ProblemType, r.Languages.Order().ToList(), r.Tests, r.Samples,
            r.IsPublished, r.ExternalKey is not null, r.Author, r.CreatedBy)).ToList();
    }

    public async Task<ProblemDetail> GetAsync(int problemId, CancellationToken ct = default)
    {
        var summary = (await ListAsync(ct)).SingleOrDefault(p => p.ProblemId == problemId)
                      ?? throw new AccountException(ErrorCodes.NotFound, "That problem was not found.", 404);
        var problem = await db.Problems.AsNoTracking().Where(p => p.ProblemId == problemId)
            .Select(p => new { p.StatementMarkdown, p.TimeLimitMs, p.MemoryLimitMb })
            .SingleAsync(ct);
        var tests = await db.TestCases.AsNoTracking().Where(t => t.ProblemId == problemId).OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId)
            .Select(t => new TestCaseView(t.TestCaseId, t.Name, t.IsSample, t.Weight, t.CompareMode, t.Input, t.ExpectedOutput))
            .ToListAsync(ct);
        var withReference = await db.ProblemLanguages.Where(l => l.ProblemId == problemId && l.ReferenceSolution != null && l.ReferenceSolution != "")
            .OrderBy(l => l.LanguageId).Select(l => l.LanguageId).ToListAsync(ct);
        return new ProblemDetail(summary, problem.StatementMarkdown, problem.TimeLimitMs, problem.MemoryLimitMb, tests, withReference);
    }

    /// <summary>
    /// FR-T-06: judges each language's reference solution on every test (through the Hub's judge queue, so it shares
    /// the workers with students' submissions). A failure means the tests or the reference are wrong.
    /// </summary>
    public async Task<ProblemValidation> ValidateAsync(int problemId, CancellationToken ct = default)
    {
        var problem = await db.Problems.AsNoTracking().Where(p => p.ProblemId == problemId)
                          .Select(p => new { p.TimeLimitMs, p.MemoryLimitMb, p.ProblemType })
                          .SingleOrDefaultAsync(ct)
                      ?? throw new AccountException(ErrorCodes.NotFound, "That problem was not found.", 404);
        var tests = await db.TestCases.AsNoTracking().Where(t => t.ProblemId == problemId).OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId)
            .Select(t => new TestCaseSpec(t.TestCaseId, t.Input, t.ExpectedOutput, t.CompareMode, t.FloatEpsilon, t.Weight, t.IsSample))
            .ToListAsync(ct);
        var languages = await db.ProblemLanguages.AsNoTracking().Where(l => l.ProblemId == problemId).OrderBy(l => l.LanguageId)
            .Select(l => new
            {
                l.LanguageId, l.ReferenceSolution, l.HarnessCode, l.Template,
                Rules = l.Blanks.Select(b => new BlankRule(b.BlankNo, b.MatchMode, b.AcceptedPattern)).ToList(),
            })
            .ToListAsync(ct);

        var judged = tests.Count(t => t.ExpectedOutput is not null);
        var jobs = languages.Select(async l =>
        {
            if (string.IsNullOrWhiteSpace(l.ReferenceSolution))
                return new LanguageValidation(l.LanguageId, ValidationOutcome.NoReference, null, 0, judged, 0, "No reference solution");
            if (problem.ProblemType == ProblemType.FillBlanks)
            {
                // §6.2: the reference must be the template with its blanks filled in, and its answers must pass the blank rules.
                var answers = l.Template is null ? null : SourceAssembler.TryExtractAnswers(l.Template, l.ReferenceSolution);
                if (answers is null)
                    return new LanguageValidation(l.LanguageId, ValidationOutcome.Failed, Verdict.BlankRuleFailed, 0, judged, 0,
                        "The reference solution doesn't match the template outside the blanks");
                var broken = SourceAssembler.CheckBlankRules(l.Rules, answers);
                if (broken.Count > 0)
                    return new LanguageValidation(l.LanguageId, ValidationOutcome.Failed, Verdict.BlankRuleFailed, 0, judged, 0,
                        $"The rule for blank {string.Join(", ", broken)} rejects the reference answer");
            }
            if (!runners.Get(l.LanguageId).IsAvailable)
                return new LanguageValidation(l.LanguageId, ValidationOutcome.CompilerMissing, null, 0, judged, 0,
                    $"The built-in {LanguageInfo.Get(l.LanguageId).Name} compiler isn't installed on this PC");

            var source = SourceAssembler.Assemble(l.LanguageId, l.ReferenceSolution, l.HarnessCode).Code;
            var result = await judge.EnqueueAsync(new SubmissionJob(Guid.NewGuid(),
                new JudgeRequest(l.LanguageId, source, tests, problem.TimeLimitMs, problem.MemoryLimitMb, 100m), $"validate:{problemId}"));
            var ok = result.Verdict == Verdict.Accepted;
            string? detail = null;
            if (!ok)
            {
                var failed = result.Results.FirstOrDefault(r => r.Verdict != Verdict.Accepted);
                var index = failed is null ? -1 : tests.FindIndex(t => t.Id == failed.TestCaseId);
                detail = result.Verdict is Verdict.CompileError or Verdict.SystemError
                    ? FirstLine(result.CompileOutput)
                    : index >= 0 ? $"Test {index + 1}{(tests[index].IsSample ? " (sample)" : "")}: {failed!.Verdict}" : null;
            }
            return new LanguageValidation(l.LanguageId, ok ? ValidationOutcome.Passed : ValidationOutcome.Failed, result.Verdict,
                result.PassedCount, result.TotalCount, result.MaxRuntimeMs, detail);
        });
        return new ProblemValidation(problemId, await Task.WhenAll(jobs));
    }

    /// <summary>"101" from "101-hello-hasa"; the database id when there is no bank key.</summary>
    public static string CodeOf(string? externalKey, int problemId)
    {
        if (externalKey is { Length: > 0 })
        {
            var dash = externalKey.IndexOf('-');
            var head = dash > 0 ? externalKey[..dash] : externalKey;
            if (head.All(char.IsAsciiDigit)) return head;
        }
        return "#" + problemId;
    }

    private static string? FirstLine(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim().Split('\n')[0].Trim() is { Length: > 160 } line ? line[..160] + "…" : text.Trim().Split('\n')[0].Trim();
}
