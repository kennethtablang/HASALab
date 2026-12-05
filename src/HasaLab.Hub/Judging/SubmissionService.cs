using System.Collections.Concurrent;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Models;
using HasaLab.Data;
using HasaLab.Hub.Sessions;
using HasaLab.Judge;
using HasaLab.Judge.Assembly;
using HasaLab.Protocol;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HasaLab.Hub.Judging;

/// <summary>A judged submission, for HASA Console's live tiles (§13.1 step 7, teacher side).</summary>
public sealed record JudgedInfo(int LabSessionId, int SessionStudentId, string StudentName, int ProblemId, string ProblemTitle,
    Verdict Verdict, decimal Score, decimal Points);

/// <summary>
/// Official judging (§13.1) on the teacher PC: a submission is saved as <see cref="Verdict.Pending"/>, judged by the
/// <see cref="JudgeService"/> queue against every test (hidden ones too), saved with its per-test results, and the
/// verdict is pushed to the student. Pending submissions left by a restart are judged again when the Hub starts.
/// </summary>
public sealed class SubmissionService(
    IDbContextFactory<HasaLabDbContext> dbFactory,
    JudgeService judge,
    IHubContext<LabHub, ILabHubClient> hub,
    ConnectionRegistry connections,
    LabEvents events,
    TimeProvider clock,
    ILogger<SubmissionService> logger) : IHostedService
{
    private const int MaxStoredOutput = 4000;
    private const int MaxCompileOutput = 8000;
    private const int MaxSampleShown = 2000;

    /// <summary>Seats with a submission in the queue (one at a time per student).</summary>
    private readonly ConcurrentDictionary<int, long> _inFlight = new();
    private readonly CancellationTokenSource _stopping = new();

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>FR-S-09. Throws <see cref="HubException"/> with a message for the student when it can't be accepted.</summary>
    public async Task<SubmitReceipt> SubmitAsync(int userId, int sessionStudentId, SubmitRequest request, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var seat = await SeatAsync(db, userId, sessionStudentId, ct);
        if (seat.Status != LabSessionStatus.Live)
            throw new HubException(seat.Status == LabSessionStatus.Paused ? "The session is paused. Submit when your instructor resumes it." : "The session has ended, so submissions are closed.");
        if (seat.Remaining == TimeSpan.Zero)
            throw new HubException("Time is up, so submissions are closed. Your last code was submitted for you.");
        var stored = await StoredCodeAsync(db, seat.ActivityId, request, ct);

        // Reserve the seat first, so two quick clicks can't queue two submissions.
        if (!_inFlight.TryAdd(sessionStudentId, 0))
            throw new HubException("Your last submission is still being judged. Wait for its result, then submit again.");
        try
        {
            var submission = new Submission
            {
                SessionStudentId = sessionStudentId, ProblemId = request.ProblemId, LanguageId = request.Language,
                SourceCode = stored, SubmittedAt = Now, Verdict = Verdict.Pending,
            };
            db.Submissions.Add(submission);
            await db.SaveChangesAsync(ct);
            _inFlight[sessionStudentId] = submission.SubmissionId;

            var ahead = judge.PendingCount;
            _ = JudgeAndPublishAsync(submission.SubmissionId);
            return new SubmitReceipt(submission.SubmissionId, ahead, submission.ProblemId);
        }
        catch
        {
            _inFlight.TryRemove(sessionStudentId, out _);
            throw;
        }
    }

    /// <summary>
    /// FR-S-14 / FR-T-14 / FR-T-17: the student's last code for each problem, sent when the Hub asked for it. Accepted while
    /// the session runs, and for <see cref="SubmissionLimits.FinalSubmitGrace"/> after time runs out or the session ends.
    /// One per problem; a problem whose latest submission has exactly this code is skipped, and so is anything invalid
    /// (one bad problem doesn't lose the others). Not limited to one submission in the queue.
    /// </summary>
    public async Task<IReadOnlyList<SubmitReceipt>> SubmitFinalAsync(int userId, int sessionStudentId, IReadOnlyList<SubmitRequest> requests,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var seat = await SeatAsync(db, userId, sessionStudentId, ct);
        var grace = SubmissionLimits.FinalSubmitGrace;
        var open = seat.Status switch
        {
            LabSessionStatus.Ended => seat.EndedAt is { } ended && Now - ended <= grace,
            _ when seat.Remaining == TimeSpan.Zero => seat.TimeUpAt is not { } up || Now - up <= grace,
            _ => true,
        };
        if (!open) throw new HubException("Submissions for this session are closed.");

        var latest = await db.Submissions.Where(s => s.SessionStudentId == sessionStudentId)
            .GroupBy(s => s.ProblemId)
            .Select(g => g.OrderByDescending(s => s.SubmissionId).Select(s => new { s.ProblemId, s.LanguageId, s.SourceCode }).First())
            .ToDictionaryAsync(s => s.ProblemId, ct);

        var created = new List<Submission>();
        foreach (var request in (requests ?? []).Take(100).GroupBy(r => r.ProblemId).Select(g => g.Last()))
        {
            string stored;
            try
            {
                stored = await StoredCodeAsync(db, seat.ActivityId, request, ct);
            }
            catch (HubException)
            {
                continue;
            }
            if (latest.TryGetValue(request.ProblemId, out var last) && last.LanguageId == request.Language && last.SourceCode == stored) continue;
            created.Add(new Submission
            {
                SessionStudentId = sessionStudentId, ProblemId = request.ProblemId, LanguageId = request.Language,
                SourceCode = stored, SubmittedAt = Now, Verdict = Verdict.Pending,
            });
        }
        if (created.Count == 0) return [];
        db.Submissions.AddRange(created);
        await db.SaveChangesAsync(ct);
        var ahead = judge.PendingCount;
        var receipts = new List<SubmitReceipt>();
        foreach (var submission in created)
        {
            _ = JudgeAndPublishAsync(submission.SubmissionId, holdsSeat: false);
            receipts.Add(new SubmitReceipt(submission.SubmissionId, ahead++, submission.ProblemId));
        }
        return receipts;
    }

    private sealed record SeatRow(int ActivityId, LabSessionStatus Status, DateTime? EndedAt, DateTime? TimeUpAt, TimeSpan? Remaining);

    private async Task<SeatRow> SeatAsync(HasaLabDbContext db, int userId, int sessionStudentId, CancellationToken ct)
    {
        var seat = await db.SessionStudents
            .Where(s => s.SessionStudentId == sessionStudentId && s.Student.UserId == userId)
            .Select(s => new
            {
                s.IsRemoved, s.LabSession.Status, s.LabSession.ActivityId, s.LabSession.StartedAt, s.LabSession.EndedAt, s.LabSession.TimeUpAt,
                s.LabSession.Activity.DurationMinutes, s.LabSession.ExtraMinutes, s.LabSession.PausedSeconds, s.LabSession.PausedAt,
            })
            .SingleOrDefaultAsync(ct)
            ?? throw new HubException("Join the session before submitting.");
        if (seat.IsRemoved) throw new HubException("Your instructor removed you from this session.");
        return new SeatRow(seat.ActivityId, seat.Status, seat.EndedAt, seat.TimeUpAt,
            SessionTime.Remaining(seat.StartedAt, seat.DurationMinutes, seat.ExtraMinutes, seat.PausedSeconds, seat.PausedAt, Now));
    }

    /// <summary>Checks the problem, language and code, and returns what is stored: the program, or a fill-in's answers as JSON.</summary>
    private static async Task<string> StoredCodeAsync(HasaLabDbContext db, int activityId, SubmitRequest request, CancellationToken ct)
    {
        var link = await db.ActivityProblems.SingleOrDefaultAsync(ap => ap.ActivityId == activityId && ap.ProblemId == request.ProblemId, ct)
                   ?? throw new HubException("That problem isn't part of this activity.");
        var problem = await db.Problems.Where(p => p.ProblemId == request.ProblemId)
            .Select(p => new
            {
                p.ProblemType,
                Offered = p.Languages.Any(l => l.LanguageId == request.Language),
                Template = p.Languages.Where(l => l.LanguageId == request.Language).Select(l => l.Template).FirstOrDefault(),
            })
            .SingleAsync(ct);
        if (!problem.Offered || !link.AllowsLanguage(request.Language))
            throw new HubException($"{Core.Languages.LanguageInfo.Get(request.Language).Name} isn't allowed for this problem.");
        return problem.ProblemType == ProblemType.FillBlanks
            ? BlankAnswersToStore(request, problem.Template)
            : CodeToStore(request);
    }

    private static string CodeToStore(SubmitRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SourceCode)) throw new HubException("There's no code to submit.");
        if (request.SourceCode.Length > SubmissionLimits.MaxSourceChars)
            throw new HubException($"Your code is longer than {SubmissionLimits.MaxSourceChars / 1024} KB, so it can't be submitted.");
        return request.SourceCode;
    }

    /// <summary>
    /// A fill-in-the-blank submission keeps only the answers, as JSON (§14.2). The program that is judged is always built
    /// from the Hub's own template, so the code around the blanks is exactly the teacher's.
    /// </summary>
    private static string BlankAnswersToStore(SubmitRequest request, string? template)
    {
        if (string.IsNullOrEmpty(template)) throw new HubException("This problem has no template in that language. Tell your instructor.");
        if (request.Blanks is null) throw new HubException("Fill in the blanks, then submit. (Update HASA Student if this keeps happening.)");
        var numbers = SourceAssembler.FindBlanks(template);
        if (request.Blanks.Keys.Any(k => !numbers.Contains(k))) throw new HubException("Your answers don't match this problem's blanks. Reopen the problem and try again.");
        if (numbers.All(n => string.IsNullOrWhiteSpace(request.Blanks.GetValueOrDefault(n)))) throw new HubException("Fill in the blanks, then submit.");
        var json = SourceAssembler.SerializeAnswers(numbers.ToDictionary(n => n, n => (request.Blanks.GetValueOrDefault(n) ?? "").Replace("\r\n", "\n")));
        if (json.Length > SubmissionLimits.MaxSourceChars)
            throw new HubException($"Your answers are longer than {SubmissionLimits.MaxSourceChars / 1024} KB, so they can't be submitted.");
        return json;
    }

    /// <summary>The verdict of one of the student's own submissions, or null while it is pending.</summary>
    public async Task<VerdictReport?> GetAsync(int userId, long submissionId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var owner = await db.Submissions.Where(s => s.SubmissionId == submissionId)
            .Select(s => (int?)s.SessionStudent.Student.UserId).SingleOrDefaultAsync(ct);
        if (owner != userId) throw new HubException("That submission was not found.");
        return await LoadReportAsync(db, submissionId, liveResult: null, ct);
    }

    /// <summary>Attempts, best score and any pending submission per problem, for the student's seat.</summary>
    public static async Task<IReadOnlyList<ProblemStanding>> StandingsAsync(HasaLabDbContext db, int sessionStudentId, CancellationToken ct = default)
    {
        var rows = await db.Submissions
            .Where(s => s.SessionStudentId == sessionStudentId)
            .GroupBy(s => s.ProblemId)
            .Select(g => new
            {
                ProblemId = g.Key,
                Attempts = g.Count(),
                Best = g.Where(s => s.Verdict != Verdict.Pending).Max(s => (decimal?)s.Score),
                Solved = g.Any(s => s.Verdict == Verdict.Accepted),
                Pending = g.Where(s => s.Verdict == Verdict.Pending).Max(s => (long?)s.SubmissionId),
            })
            .ToListAsync(ct);
        return rows.Select(r => new ProblemStanding(r.ProblemId, r.Attempts, r.Best ?? 0m, r.Solved, r.Pending)).ToList();
    }

    // ── Judging ───────────────────────────────────────────────────────────────────────

    /// <param name="holdsSeat">A regular submission occupies the student's one place in the queue until judged; final ones don't.</param>
    private async Task JudgeAndPublishAsync(long submissionId, bool holdsSeat = true)
    {
        int? seatId = null;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(_stopping.Token);
            var job = await db.Submissions.Where(s => s.SubmissionId == submissionId)
                .Select(s => new
                {
                    s.SessionStudentId, s.LanguageId, s.SourceCode, s.ProblemId, s.Problem.Title, s.Problem.TimeLimitMs, s.Problem.MemoryLimitMb,
                    s.SessionStudent.LabSessionId, StudentName = s.SessionStudent.Student.DisplayName, UserId = s.SessionStudent.Student.UserId,
                    Points = s.SessionStudent.LabSession.Activity.Problems.Where(ap => ap.ProblemId == s.ProblemId).OrderBy(ap => ap.ActivityId).Select(ap => ap.Points).First(),
                    Harness = s.Problem.Languages.Where(l => l.LanguageId == s.LanguageId).OrderBy(l => l.ProblemId).Select(l => l.HarnessCode).FirstOrDefault(),
                    s.Problem.ProblemType,
                    Template = s.Problem.Languages.Where(l => l.LanguageId == s.LanguageId).OrderBy(l => l.ProblemId).Select(l => l.Template).FirstOrDefault(),
                })
                .SingleAsync(_stopping.Token);
            if (holdsSeat)
            {
                seatId = job.SessionStudentId;
                _inFlight[job.SessionStudentId] = submissionId;
            }

            var tests = await db.TestCases.Where(t => t.ProblemId == job.ProblemId).OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId)
                .Select(t => new TestCaseSpec(t.TestCaseId, t.Input, t.ExpectedOutput, t.CompareMode, t.FloatEpsilon, t.Weight, t.IsSample))
                .ToListAsync(_stopping.Token);
            JudgeResult result;
            if (job.ProblemType == ProblemType.FillBlanks && job.Template is not null)
            {
                // §6.2: answer rules first (Blank Rule Failed, no tests run), then the filled-in template is judged like any program.
                var answers = SourceAssembler.ParseAnswers(job.SourceCode) ?? [];
                var rules = await db.Blanks.Where(b => b.ProblemId == job.ProblemId && b.LanguageId == job.LanguageId && b.MatchMode != BlankMatchMode.None)
                    .Select(b => new { b.BlankNo, b.MatchMode, b.AcceptedPattern, b.Hint }).ToListAsync(_stopping.Token);
                var failed = SourceAssembler.CheckBlankRules(rules.Select(r => new BlankRule(r.BlankNo, r.MatchMode, r.AcceptedPattern)), answers);
                if (failed.Count > 0)
                {
                    result = JudgeResult.BlankRuleFailed(string.Join("\n", failed.Order().Select(no =>
                        $"Blank {no} isn't in the form this problem asks for." + (rules.First(r => r.BlankNo == no).Hint is { Length: > 0 } hint ? $" Hint: {hint}" : ""))),
                        tests.Count);
                }
                else
                {
                    var filled = SourceAssembler.FillBlanks(job.Template, answers);
                    var source = SourceAssembler.Assemble(job.LanguageId, filled, job.Harness).Code;
                    result = await judge.EnqueueAsync(new SubmissionJob(Guid.NewGuid(),
                        new JudgeRequest(job.LanguageId, source, tests, job.TimeLimitMs, job.MemoryLimitMb, job.Points), submissionId));
                }
            }
            else
            {
                var source = SourceAssembler.Assemble(job.LanguageId, job.SourceCode, job.Harness).Code;
                var request = new JudgeRequest(job.LanguageId, source, tests, job.TimeLimitMs, job.MemoryLimitMb, job.Points);
                result = await judge.EnqueueAsync(new SubmissionJob(Guid.NewGuid(), request, submissionId));
            }
            await SaveAsync(db, submissionId, result);

            var report = await LoadReportAsync(db, submissionId, result, _stopping.Token);
            if (report is not null && job.UserId is { } userId && connections.FindByUser(userId) is { } online)
                await hub.Clients.Client(online.ConnectionId).VerdictReady(report);
            events.RaiseSubmissionJudged(new JudgedInfo(job.LabSessionId, job.SessionStudentId, job.StudentName, job.ProblemId, job.Title,
                result.Verdict, result.Verdict == Verdict.SystemError ? 0m : result.Score, job.Points));
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
            // Hub stopping: the submission stays Pending and is judged at the next start.
        }
        catch (Exception e)
        {
            logger.LogError(e, "Judging submission {SubmissionId} failed", submissionId);
        }
        finally
        {
            if (seatId is { } seat) _inFlight.TryRemove(new KeyValuePair<int, long>(seat, submissionId));
        }
    }

    private static async Task SaveAsync(HasaLabDbContext db, long submissionId, JudgeResult result)
    {
        var submission = await db.Submissions.SingleAsync(s => s.SubmissionId == submissionId);
        submission.Verdict = result.Verdict;
        submission.Score = result.Verdict == Verdict.SystemError ? 0m : decimal.Round(result.Score, 2);
        submission.CompileOutput = Clip(result.CompileOutput, MaxCompileOutput);
        submission.MaxRuntimeMs = (int)Math.Min(result.MaxRuntimeMs, int.MaxValue);
        foreach (var r in result.Results.Where(r => r.TestCaseId > 0))
        {
            db.SubmissionResults.Add(new SubmissionResult
            {
                SubmissionId = submissionId, TestCaseId = r.TestCaseId, Verdict = r.Verdict,
                RuntimeMs = (int)Math.Min(r.RuntimeMs, int.MaxValue), MemoryKb = (int)Math.Min(r.MemoryKb, int.MaxValue),
                ActualOutput = Clip(r.ActualOutput, MaxStoredOutput),
            });
        }
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// The student's view of a judged submission. Samples show their input, expected and actual output; hidden tests
    /// show only pass/fail and time (FR-S-09). <paramref name="liveResult"/> adds the samples' error output, which isn't stored.
    /// </summary>
    internal static async Task<VerdictReport?> LoadReportAsync(HasaLabDbContext db, long submissionId, JudgeResult? liveResult, CancellationToken ct)
    {
        var s = await db.Submissions.AsNoTracking().Where(x => x.SubmissionId == submissionId)
            .Select(x => new
            {
                x.SubmissionId, x.ProblemId, x.LanguageId, x.Verdict, x.Score, x.CompileOutput, x.MaxRuntimeMs, x.SubmittedAt,
                Points = x.SessionStudent.LabSession.Activity.Problems.Where(ap => ap.ProblemId == x.ProblemId).OrderBy(ap => ap.ActivityId).Select(ap => ap.Points).First(),
            })
            .SingleAsync(ct);
        if (s.Verdict == Verdict.Pending) return null;

        var tests = await db.TestCases.AsNoTracking().Where(t => t.ProblemId == s.ProblemId).OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId)
            .Select(t => new { t.TestCaseId, t.IsSample, t.Input, t.ExpectedOutput })
            .ToListAsync(ct);
        var results = await db.SubmissionResults.AsNoTracking().Where(r => r.SubmissionId == submissionId)
            .ToDictionaryAsync(r => r.TestCaseId, ct);
        var stderr = liveResult?.Results.ToDictionary(r => r.TestCaseId, r => r.Stderr) ?? [];

        var verdicts = new List<TestVerdict>();
        var number = 0;
        foreach (var t in tests.Where(t => t.ExpectedOutput is not null))
        {
            number++;
            if (!results.TryGetValue(t.TestCaseId, out var r)) continue;   // compile error: no test ran
            verdicts.Add(t.IsSample
                ? new TestVerdict(number, true, r.Verdict, r.RuntimeMs, Clip(t.Input, MaxSampleShown), Clip(t.ExpectedOutput, MaxSampleShown),
                    Clip(r.ActualOutput, MaxSampleShown), Clip(stderr.GetValueOrDefault(t.TestCaseId), MaxSampleShown) is { Length: > 0 } err ? err : null)
                : new TestVerdict(number, false, r.Verdict, r.RuntimeMs, null, null, null, null));
        }

        return new VerdictReport(s.SubmissionId, s.ProblemId, s.LanguageId, s.Verdict, s.Score, s.Points,
            verdicts.Count(v => v.Verdict == Verdict.Accepted), number, s.CompileOutput is { Length: > 0 } ? s.CompileOutput : null,
            s.MaxRuntimeMs, new DateTimeOffset(DateTime.SpecifyKind(s.SubmittedAt, DateTimeKind.Utc)), verdicts);
    }

    private static string? Clip(string? text, int max) => text is null ? null : text.Length <= max ? text : text[..max] + "\n…";

    // ── Resume after a restart (NFR-05) ──────────────────────────────────────────────

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var pending = await db.Submissions.Where(s => s.Verdict == Verdict.Pending).OrderBy(s => s.SubmissionId)
            .Select(s => s.SubmissionId).ToListAsync(cancellationToken);
        if (pending.Count > 0) logger.LogInformation("Judging {Count} submission(s) left pending by the last run", pending.Count);
        foreach (var id in pending) _ = JudgeAndPublishAsync(id);
    }

    /// <summary>Judges any pending submissions again (used at start; public for tests).</summary>
    public Task ResumePendingAsync(CancellationToken ct = default) => StartAsync(ct);

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping.Cancel();
        return Task.CompletedTask;
    }
}
