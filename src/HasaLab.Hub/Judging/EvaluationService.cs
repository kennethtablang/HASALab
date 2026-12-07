using System.Diagnostics;
using System.Text.Json;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Judge.Assembly;
using HasaLab.Mentor;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HasaLab.Hub.Judging;

/// <summary>One evaluation in HASA Console's list (FR-T-30).</summary>
public sealed record EvaluationRow(long AiEvaluationId, long SubmissionId, int SessionStudentId, string StudentName, int ProblemId, string ProblemCode,
    AiEvaluationStatus Status, string? Provider, decimal? QualityPoints, decimal? QualityMax, int? DurationMs, string? Note);

/// <summary>A session's evaluation progress: counts by status and every row.</summary>
public sealed record EvaluationProgress(int Queued, int Running, int Drafted, int Deferred, int NeedsReview, int Failed, IReadOnlyList<EvaluationRow> Rows);

/// <summary>Everything HASA Mentor said about one submission (shown to the teacher; students only see it once returned, Phase 11).</summary>
public sealed record EvaluationDetail(EvaluationRow Row, string Code, string LanguageName, string? ModelId,
    IReadOnlyList<(string Criterion, decimal Score, int Max, string? Justification)> Criteria,
    string? Summary, IReadOnlyList<string> Strengths, IReadOnlyList<ImprovementItem> Improvements,
    IReadOnlyList<(int StartLine, int EndLine, LineCommentSeverity Severity, string Comment)> LineComments);

/// <summary>FR-T-36: what the AI has done for this teacher's sessions.</summary>
public sealed record AiUsage(int Completed, int Queued, int Deferred, int NeedsReview, int Failed, int Local, int Cloud,
    double? AverageSeconds, long CloudInputTokens, long CloudOutputTokens, string? LastProblem);

/// <summary>
/// HASA Mentor evaluation of submissions (§13.7, FR-T-30). Jobs are <see cref="AiEvaluation"/> rows: queued after a
/// session ends (the default), on each Accepted, or on demand, for each student's final submission per problem (best
/// score, latest among equals). One job runs at a time, because the free local model uses the whole AI PC. If no AI
/// answers, the job is deferred and tried again later; an answer that stays invalid needs a person. Evaluations are
/// drafts: nothing reaches a student until the teacher returns it (§13.8, Phase 11). Fill-in-the-blank problems aren't
/// evaluated (the student wrote only the blanks).
/// </summary>
public sealed class EvaluationService(
    IDbContextFactory<HasaLabDbContext> dbFactory,
    LabEvents events,
    TimeProvider clock,
    ILogger<EvaluationService> logger) : BackgroundService
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan IdlePoll = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _wake = new(0);

    /// <summary>Builds the provider chain from the settings; tests swap in a fake AI.</summary>
    public Func<MentorSettings, EvaluationRouter> RouterFactory { get; set; } = EvaluationRouter.FromSettings;

    /// <summary>Raised when an evaluation changes state (labSessionId), for HASA Console's progress.</summary>
    public event Action<int>? Changed;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        // A job that was running when the Hub stopped starts again.
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
            await db.AiEvaluations.Where(e => e.Status == AiEvaluationStatus.Running)
                .ExecuteUpdateAsync(u => u.SetProperty(e => e.Status, AiEvaluationStatus.Queued), cancellationToken);
        events.SessionEnded += OnSessionEnded;
        events.SubmissionJudged += OnJudged;
        await base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        events.SessionEnded -= OnSessionEnded;
        events.SubmissionJudged -= OnJudged;
        await base.StopAsync(cancellationToken);
    }

    private void OnSessionEnded(int labSessionId) => _ = Safely(async () =>
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if ((await AiSettings.LoadAsync(db)).Trigger == EvaluationTrigger.AfterSession) await QueueCoreAsync(db, labSessionId, null, regenerate: false);
    });

    /// <summary>
    /// OnAccepted: each accepted submission. AfterSession: a student's last code, sent when the session ended (FR-T-17),
    /// is judged after <see cref="OnSessionEnded"/> built the queue, so it's queued when it's judged.
    /// </summary>
    private void OnJudged(JudgedInfo info) => _ = Safely(async () =>
    {
        if (info.Verdict is Verdict.Pending or Verdict.SystemError) return;
        await using var db = await dbFactory.CreateDbContextAsync();
        var trigger = (await AiSettings.LoadAsync(db)).Trigger;
        var queue = trigger switch
        {
            EvaluationTrigger.OnAccepted => info.Verdict == Verdict.Accepted,
            EvaluationTrigger.AfterSession => await db.LabSessions.AnyAsync(s => s.LabSessionId == info.LabSessionId && s.Status == LabSessionStatus.Ended),
            _ => false,
        };
        if (queue) await QueueCoreAsync(db, info.LabSessionId, [info.SessionStudentId], regenerate: false, problemId: info.ProblemId);
    });

    /// <summary>Runs off the raiser's thread (judging, ending a session), so other listeners aren't held up.</summary>
    private async Task Safely(Func<Task> work)
    {
        try { await Task.Run(work); }
        catch (Exception e) { logger.LogWarning(e, "Queueing evaluations failed"); }
    }

    // ── Teacher actions ──────────────────────────────────────────────────────────────────

    /// <summary>FR-T-30 on demand: queue the session's final submissions (all students, or some). Returns how many were queued.</summary>
    public async Task<int> QueueAsync(int teacherId, int labSessionId, IReadOnlyCollection<int>? sessionStudentIds = null, bool regenerate = false,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await OwnAsync(db, teacherId, labSessionId, ct);
        return await QueueCoreAsync(db, labSessionId, sessionStudentIds, regenerate, ct);
    }

    private async Task<int> QueueCoreAsync(HasaLabDbContext db, int labSessionId, IReadOnlyCollection<int>? seats, bool regenerate, CancellationToken ct = default,
        int? problemId = null)
    {
        var session = await db.LabSessions.Where(s => s.LabSessionId == labSessionId).Select(s => new { s.ActivityId }).SingleAsync(ct);
        var subs = await db.Submissions
            .Where(s => s.SessionStudent.LabSessionId == labSessionId && s.Verdict != Verdict.Pending && s.Verdict != Verdict.SystemError
                        && s.Problem.ProblemType != ProblemType.FillBlanks)
            .Where(s => seats == null || seats.Contains(s.SessionStudentId))
            .Where(s => problemId == null || s.ProblemId == problemId)
            .Select(s => new { s.SubmissionId, s.SessionStudentId, s.ProblemId, s.Score })
            .ToListAsync(ct);
        var finals = subs.GroupBy(s => (s.SessionStudentId, s.ProblemId))
            .Select(g => g.OrderByDescending(s => s.Score).ThenByDescending(s => s.SubmissionId).First()).ToList();
        var ids = finals.Select(f => f.SubmissionId).ToList();
        var existing = await db.AiEvaluations.Where(e => ids.Contains(e.SubmissionId))
            .Select(e => new { e.SubmissionId, e.Status }).ToListAsync(ct);
        var queued = 0;
        foreach (var final in finals)
        {
            var current = existing.Where(e => e.SubmissionId == final.SubmissionId).Select(e => e.Status).ToList();
            var busy = current.Any(s => s is AiEvaluationStatus.Queued or AiEvaluationStatus.Running or AiEvaluationStatus.Deferred);
            var done = current.Any(s => s == AiEvaluationStatus.Drafted);
            if (busy || (done && !regenerate)) continue;
            db.AiEvaluations.Add(new AiEvaluation
            {
                SubmissionId = final.SubmissionId,
                RubricId = await RubricService.ResolveAsync(db, session.ActivityId, final.ProblemId, ct),
                Status = AiEvaluationStatus.Queued,
                QueuedAt = Now,
            });
            queued++;
        }
        if (queued == 0) return 0;
        await db.SaveChangesAsync(ct);
        _wake.Release();
        Changed?.Invoke(labSessionId);
        return queued;
    }

    public async Task<EvaluationProgress> ProgressAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await OwnAsync(db, teacherId, labSessionId, ct);
        var rows = await Rows(db, e => e.Submission.SessionStudent.LabSessionId == labSessionId).ToListAsync(ct);
        var latest = rows.GroupBy(r => r.SubmissionId).Select(g => WithCode(g.OrderByDescending(r => r.AiEvaluationId).First()))
            .OrderBy(r => r.StudentName).ThenBy(r => r.ProblemCode).ToList();
        int Count(AiEvaluationStatus status) => latest.Count(r => r.Status == status);
        return new EvaluationProgress(Count(AiEvaluationStatus.Queued), Count(AiEvaluationStatus.Running), Count(AiEvaluationStatus.Drafted),
            Count(AiEvaluationStatus.Deferred), Count(AiEvaluationStatus.NeedsManualReview), Count(AiEvaluationStatus.Failed), latest);
    }

    public async Task<EvaluationDetail> DetailAsync(int teacherId, long aiEvaluationId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await Rows(db, e => e.AiEvaluationId == aiEvaluationId && e.Submission.SessionStudent.LabSession.Activity.TeacherId == teacherId).SingleOrDefaultAsync(ct)
                  ?? throw new AccountException(ErrorCodes.NotFound, "That evaluation was not found.", 404);
        var eval = await db.AiEvaluations.Where(e => e.AiEvaluationId == aiEvaluationId).AsSplitQuery()
            .Select(e => new
            {
                e.ModelId, e.Summary, e.StrengthsJson, e.ImprovementsJson, e.Submission.SourceCode, e.Submission.LanguageId, e.Submission.ProblemId,
                e.Submission.Problem.ProblemType,
                Scores = e.Scores.OrderBy(s => s.Criterion.SortOrder).Select(s => new { s.Criterion.Name, s.Score, s.Criterion.MaxPoints, s.Justification }).ToList(),
                Lines = e.LineComments.Where(l => !l.IsHidden).OrderBy(l => l.StartLine).Select(l => new { l.StartLine, l.EndLine, l.Severity, l.Comment }).ToList(),
            })
            .SingleAsync(ct);
        return new EvaluationDetail(WithCode(row), eval.SourceCode, LanguageInfo.Get(eval.LanguageId).Name, eval.ModelId,
            [.. eval.Scores.Select(s => (s.Name, s.Score, s.MaxPoints, s.Justification))],
            eval.Summary, Deserialize<List<string>>(eval.StrengthsJson) ?? [], Deserialize<List<ImprovementItem>>(eval.ImprovementsJson) ?? [],
            [.. eval.Lines.Select(l => (l.StartLine, l.EndLine, l.Severity, l.Comment))]);
    }

    /// <summary>FR-T-36: across this teacher's sessions.</summary>
    public async Task<AiUsage> UsageAsync(int teacherId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var mine = db.AiEvaluations.Where(e => e.Submission.SessionStudent.LabSession.Activity.TeacherId == teacherId);
        var stats = await mine.GroupBy(_ => 1).Select(g => new
        {
            Completed = g.Count(e => e.Status == AiEvaluationStatus.Drafted),
            Queued = g.Count(e => e.Status == AiEvaluationStatus.Queued || e.Status == AiEvaluationStatus.Running),
            Deferred = g.Count(e => e.Status == AiEvaluationStatus.Deferred),
            NeedsReview = g.Count(e => e.Status == AiEvaluationStatus.NeedsManualReview),
            Failed = g.Count(e => e.Status == AiEvaluationStatus.Failed),
            Local = g.Count(e => e.Status == AiEvaluationStatus.Drafted && e.Provider == AiProviderKind.Local),
            Cloud = g.Count(e => e.Status == AiEvaluationStatus.Drafted && e.Provider == AiProviderKind.Cloud),
            AverageMs = g.Where(e => e.Status == AiEvaluationStatus.Drafted && e.DurationMs != null).Average(e => (double?)e.DurationMs),
            CloudIn = g.Where(e => e.Provider == AiProviderKind.Cloud).Sum(e => (long?)e.InputTokens) ?? 0,
            CloudOut = g.Where(e => e.Provider == AiProviderKind.Cloud).Sum(e => (long?)e.OutputTokens) ?? 0,
        }).SingleOrDefaultAsync(ct);
        var lastProblem = await mine.Where(e => e.Status == AiEvaluationStatus.Deferred || e.Status == AiEvaluationStatus.Failed || e.Status == AiEvaluationStatus.NeedsManualReview)
            .OrderByDescending(e => e.CompletedAt).Select(e => e.Summary).FirstOrDefaultAsync(ct);
        return stats is null
            ? new AiUsage(0, 0, 0, 0, 0, 0, 0, null, 0, 0, null)
            : new AiUsage(stats.Completed, stats.Queued, stats.Deferred, stats.NeedsReview, stats.Failed, stats.Local, stats.Cloud,
                stats.AverageMs / 1000, stats.CloudIn, stats.CloudOut, lastProblem);
    }

    // ── The worker ───────────────────────────────────────────────────────────────────────

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await RunNextAsync(stoppingToken)) await _wake.WaitAsync(IdlePoll, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                logger.LogError(e, "The evaluation worker failed; it carries on");
                try { await Task.Delay(IdlePoll, stoppingToken); } catch (OperationCanceledException) { return; }
            }
        }
    }

    /// <summary>Runs the next due job, if any. Returns false when there was nothing to do (or the AI is off).</summary>
    public async Task<bool> RunNextAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var settings = await AiSettings.LoadAsync(db, ct);
        if (settings.Mode == MentorMode.Off) return false;
        var retryBefore = Now - RetryAfter;
        var job = await db.AiEvaluations
            .Where(e => e.Status == AiEvaluationStatus.Queued || (e.Status == AiEvaluationStatus.Deferred && e.CompletedAt < retryBefore))
            .OrderBy(e => e.Status).ThenBy(e => e.QueuedAt).ThenBy(e => e.AiEvaluationId)
            .FirstOrDefaultAsync(ct);
        if (job is null) return false;

        // Claim it: only one worker can move it from its current status to Running.
        var from = job.Status;
        var claimed = await db.AiEvaluations.Where(e => e.AiEvaluationId == job.AiEvaluationId && e.Status == from)
            .ExecuteUpdateAsync(u => u.SetProperty(e => e.Status, AiEvaluationStatus.Running).SetProperty(e => e.Attempts, e => (byte)(e.Attempts + 1)), ct);
        if (claimed == 0) return true;   // someone else took it; look again
        await db.Entry(job).ReloadAsync(ct);
        var sessionId = await db.Submissions.Where(s => s.SubmissionId == job.SubmissionId).Select(s => s.SessionStudent.LabSessionId).SingleAsync(ct);
        Changed?.Invoke(sessionId);

        var watch = Stopwatch.StartNew();
        try
        {
            // Inside the try: a job that can't even be prepared ends Failed, not stuck in Running.
            var (request, passedAny, criteria) = await BuildRequestAsync(db, job, settings, ct);
            var router = RouterFactory(settings.ToMentorSettings());
            if (!router.IsConfigured) throw new MentorUnavailableException("No AI is set up (check the AI settings).");
            var result = await router.EvaluateAsync(request, ct);
            await SaveResultAsync(db, job, result, criteria, passedAny, settings, (int)watch.ElapsedMilliseconds, router, ct);
        }
        catch (MentorUnavailableException e)
        {
            Finish(job, AiEvaluationStatus.Deferred, e.Message);
        }
        catch (JsonException)
        {
            Finish(job, AiEvaluationStatus.NeedsManualReview, "The AI's answer couldn't be read, even after a retry. Grade this one yourself or try again.");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogWarning(e, "Evaluating submission {SubmissionId} failed", job.SubmissionId);
            Finish(job, AiEvaluationStatus.Failed, "The evaluation failed unexpectedly. Try again.");
        }
        await db.SaveChangesAsync(CancellationToken.None);
        Changed?.Invoke(sessionId);
        return true;
    }

    private void Finish(AiEvaluation job, AiEvaluationStatus status, string note)
    {
        job.Status = status;
        job.Summary = note;
        job.CompletedAt = Now;
    }

    private static async Task<(EvaluationRequest Request, bool PassedAny, List<RubricCriterion> Criteria)> BuildRequestAsync(
        HasaLabDbContext db, AiEvaluation job, AiSettings settings, CancellationToken ct)
    {
        var sub = await db.Submissions.Where(s => s.SubmissionId == job.SubmissionId)
            .Select(s => new
            {
                s.SourceCode, s.LanguageId, s.Verdict, s.CompileOutput, s.Problem.Title, s.Problem.StatementMarkdown, Topic = s.Problem.Topic.Title,
                Passed = s.Results.Count(r => r.Verdict == Verdict.Accepted), Total = s.Results.Count(),
            })
            .SingleAsync(ct);
        var criteria = await db.RubricCriteria.Where(c => c.RubricId == job.RubricId).OrderBy(c => c.SortOrder).ToListAsync(ct);
        var summary = sub.Verdict switch
        {
            Verdict.Accepted => sub.Total > 0 ? $"Accepted: all {sub.Total} tests passed." : "Accepted: every test passed.",
            Verdict.CompileError => "Compile error: the program did not compile, so no test passed.\n" + Clip(sub.CompileOutput, 1500),
            _ => $"{sub.Verdict}: {sub.Passed} of {sub.Total} tests passed." + (string.IsNullOrWhiteSpace(sub.CompileOutput) ? "" : "\n" + Clip(sub.CompileOutput, 1500)),
        };
        var request = new EvaluationRequest(sub.Title, sub.StatementMarkdown, sub.Topic, LanguageInfo.Get(sub.LanguageId).Name, sub.SourceCode,
            [.. criteria.Select(c => new EvaluationCriterion(c.Name, c.Description, c.MaxPoints))], summary, settings.FeedbackLanguage);
        return (request, sub.Verdict == Verdict.Accepted || sub.Passed > 0, criteria);
    }

    private async Task SaveResultAsync(HasaLabDbContext db, AiEvaluation job, EvaluationResult result, List<RubricCriterion> criteria, bool passedAny,
        AiSettings settings, int durationMs, EvaluationRouter router, CancellationToken ct)
    {
        var provider = router.Providers.FirstOrDefault(p => p.Name == result.Provider);
        job.Status = AiEvaluationStatus.Drafted;
        job.Provider = provider?.IsLocal == false ? AiProviderKind.Cloud : AiProviderKind.Local;
        job.ModelId = result.ModelId;
        job.PromptVersion = EvaluationPrompt.Version;
        // §13.7.2: with no test passed, quality points wait for at least one (configurable); the feedback still helps.
        job.QualityPoints = settings.QualityNeedsPassedTest && !passedAny ? 0 : result.Points;
        job.QualityMax = result.MaxPoints;
        job.Summary = result.Summary;
        job.StrengthsJson = JsonSerializer.Serialize(result.Strengths);
        job.ImprovementsJson = JsonSerializer.Serialize(result.Improvements);
        job.InputTokens = result.InputTokens;
        job.OutputTokens = result.OutputTokens;
        job.DurationMs = durationMs;
        job.CompletedAt = Now;
        // The validated result has one score per rubric criterion, in the rubric's order (EvaluationPrompt.Parse).
        foreach (var (criterion, score) in criteria.Zip(result.Criteria))
            db.AiCriterionScores.Add(new AiCriterionScore { AiEvaluationId = job.AiEvaluationId, CriterionId = criterion.CriterionId, Score = score.Score, Justification = score.Justification });
        foreach (var line in result.LineComments)
            db.AiLineComments.Add(new AiLineComment
            {
                AiEvaluationId = job.AiEvaluationId, StartLine = line.StartLine, EndLine = line.EndLine, Comment = line.Comment,
                Severity = line.Severity switch { LineSeverity.Warning => LineCommentSeverity.Warning, LineSeverity.Suggestion => LineCommentSeverity.Suggestion, _ => LineCommentSeverity.Info },
            });
        // After Regenerate, HASA Console shows this newer draft instead of the version the teacher approved, so that
        // approval no longer matches what's shown: it must be approved again before it's returned (FR-T-31/32).
        await db.SubmissionReviews.Where(r => r.SubmissionId == job.SubmissionId && r.Status == ReviewStatus.Approved)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, ReviewStatus.Draft), ct);
    }

    /// <summary>Rows for the evaluations matching <paramref name="filter"/> (filtered before projecting, so EF can translate it).</summary>
    private static IQueryable<EvaluationRow> Rows(HasaLabDbContext db, System.Linq.Expressions.Expression<Func<AiEvaluation, bool>> filter) =>
        db.AiEvaluations.Where(filter).Select(e => new EvaluationRow(e.AiEvaluationId, e.SubmissionId, e.Submission.SessionStudentId,
            e.Submission.SessionStudent.Student.LastName + ", " + e.Submission.SessionStudent.Student.FirstName,
            e.Submission.ProblemId, e.Submission.Problem.ExternalKey ?? "",   // turned into the short code by WithCode
            e.Status, e.ModelId, e.QualityPoints, e.QualityMax, e.DurationMs,
            e.Status == AiEvaluationStatus.Drafted ? null : e.Summary));

    private static EvaluationRow WithCode(EvaluationRow row) =>
        row with { ProblemCode = ProblemCatalog.CodeOf(row.ProblemCode.Length == 0 ? null : row.ProblemCode, row.ProblemId) };

    private static async Task OwnAsync(HasaLabDbContext db, int teacherId, int labSessionId, CancellationToken ct)
    {
        if (!await db.LabSessions.AnyAsync(s => s.LabSessionId == labSessionId && s.Activity.TeacherId == teacherId, ct))
            throw new AccountException(ErrorCodes.SessionNotFound, "That session was not found.", 404);
    }

    private static T? Deserialize<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json); }
        catch (JsonException) { return null; }
    }

    private static string Clip(string? text, int max) => text is null ? "" : text.Length <= max ? text : text[..max] + "…";

    public override void Dispose()
    {
        _wake.Dispose();
        base.Dispose();
    }
}
