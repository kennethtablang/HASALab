using System.Net;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Mentor;
using HasaLab.Protocol;
using HasaLab.Student.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Hub.Tests;

/// <summary>Both change the lab-wide AI settings, so they don't run at the same time.</summary>
[CollectionDefinition(Name)]
public sealed class AiSettingsCollection
{
    public const string Name = "AI settings";
}

/// <summary>Phase 11 (§13.8, FR-T-31–35, FR-S-18–20): review, Return Work, My Work and clarifications.</summary>
[Collection(AiSettingsCollection.Name)]
public class ReviewTests(HubFixture hub) : IAsyncLifetime
{
    /// <summary>Scores every criterion one below its max, with one line comment.</summary>
    private sealed class FakeAi : IRubricEvaluator
    {
        public string Name => "Fake local AI";
        public string ModelId => "fake-coder:1b";
        public bool IsLocal => true;

        public Task<(string Json, int? InputTokens, int? OutputTokens)> EvaluateRawAsync(EvaluationRequest request, CancellationToken ct = default)
        {
            var criteria = string.Join(",", request.Criteria.Select(c =>
                $$"""{"criterion":"{{c.Name}}","score":{{c.MaxPoints - 1}},"maxScore":{{c.MaxPoints}},"justification":"Mostly good."}"""));
            return Task.FromResult<(string, int?, int?)>(($$"""
                {"criteria":[{{criteria}}],"summary":"Clear and correct.","strengths":["Good names"],
                 "improvements":[{"title":"Validate input","explanation":"Check for empty input.","line":1,"exampleSnippet":null}],
                 "lineComments":[{"startLine":1,"endLine":1,"severity":"Suggestion","comment":"Consider a clearer name."}]}
                """, 300, 120));
        }
    }

    private readonly List<HubClient> _clients = [];
    private EvaluationService Evaluations => hub.Services.GetRequiredService<EvaluationService>();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        Evaluations.RouterFactory = _ => new EvaluationRouter([new FakeAi()]);
        if (hub.IsAvailable)
            await hub.WithAccountsAsync((_, db) => AiSettings.SaveAsync(db, new AiSettings(Trigger: EvaluationTrigger.Manual)));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
        Evaluations.RouterFactory = EvaluationRouter.FromSettings;
        if (hub.IsAvailable) await hub.WithAccountsAsync((_, db) => AiSettings.SaveAsync(db, new AiSettings()));
    }

    private Task<T> Use<T>(Func<ReviewService, Task<T>> action) => hub.WithServiceAsync(action);

    private async Task<HubClient> StudentAsync(Section section, string number)
    {
        var client = new HubClient("PC-" + number, "0.9.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        await client.ProbeAsync(hub.Server.BaseAddress, Ct);
        await client.RegisterAsync(new RegisterRequest(number, "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), Ct);
        await client.LoginAsync(number, "secret123", Ct);
        await client.ConnectAsync(Ct);
        return client;
    }

    private async Task DrainAsync()
    {
        for (var i = 0; i < 100 && await Evaluations.RunNextAsync(Ct); i++) { }
    }

    private sealed record Setup(Teacher Teacher, Section Section, LabSession Session, HubClient Ana, long AnaPrimes, long AnaFill, long BenPrimes);

    /// <summary>Ana (signed in) solved 111 after a wrong try, and 120 (fill-in); Ben's 111 doesn't compile.</summary>
    private async Task<Setup> SessionAsync(string tag, bool evaluate = true, bool end = true)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [new ClassListRow(tag + "-1", "Cruz", "Ana", null), new ClassListRow(tag + "-2", "Reyes", "Ben", null)]));
        var ana = await StudentAsync(section, tag + "-1");
        var (primes, fill, template) = await hub.WithAccountsAsync(async (_, db) =>
        {
            var p = (await db.Problems.SingleAsync(x => x.ExternalKey!.StartsWith("111-"))).ProblemId;
            var f = await db.Problems.SingleAsync(x => x.ExternalKey!.StartsWith("120-"));
            var language = await db.ProblemLanguages.Where(l => l.ProblemId == f.ProblemId).Select(l => l.LanguageId).FirstAsync();
            return (p, f.ProblemId, language);
        });
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Review " + tag, 45, false, false, ShieldTrigger.OnAccepted,
                [new ActivityProblemDraft(primes, 20, []), new ActivityProblemDraft(fill, 10, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        var ids = await hub.WithAccountsAsync(async (_, db) =>
        {
            var students = await db.Students.Where(s => s.SectionId == section.SectionId).OrderBy(s => s.StudentNumber).ToListAsync();
            var seats = students.Select(s => new SessionStudent { LabSessionId = session.LabSessionId, StudentId = s.StudentId, JoinedAt = DateTime.UtcNow }).ToList();
            db.SessionStudents.AddRange(seats);
            await db.SaveChangesAsync();
            Submission Sub(SessionStudent seat, int problem, LanguageId language, Verdict verdict, decimal score, string code) => new()
            {
                SessionStudentId = seat.SessionStudentId, ProblemId = problem, LanguageId = language, Verdict = verdict, Score = score,
                SubmittedAt = DateTime.UtcNow, SourceCode = code,
            };
            var good = Sub(seats[0], primes, LanguageId.Python, Verdict.Accepted, 20, "n = int(input())\nprint(*[p for p in range(2, n + 1) if all(p % d for d in range(2, p))])");
            var answers = Sub(seats[0], fill, template, Verdict.Accepted, 10, "{\"1\":\"x\"}");
            var broken = Sub(seats[1], primes, LanguageId.Python, Verdict.CompileError, 0, "print(");
            db.Submissions.AddRange(Sub(seats[0], primes, LanguageId.Python, Verdict.WrongAnswer, 5, "print(2)"), good, answers, broken);
            await db.SaveChangesAsync();
            return (good.SubmissionId, answers.SubmissionId, broken.SubmissionId);
        });
        if (evaluate)
        {
            await Evaluations.QueueAsync(teacher.TeacherId, session.LabSessionId, ct: Ct);
            await DrainAsync();
        }
        if (end) await hub.WithServiceAsync<SessionService, bool>(async s => { await s.EndAsync(teacher.TeacherId, session.LabSessionId, "done"); return true; });
        return new Setup(teacher, section, session, ana, ids.Item1, ids.Item2, ids.Item3);
    }

    private static ReviewDraft DraftOf(ReviewDetail d) => new(d.Row.SubmissionId, d.GradeQuality,
        [.. d.Criteria.Select(c => new ReviewScore(c.CriterionId, c.Score, c.Justification))], d.Summary, d.Strengths, d.Improvements, d.LineComments, d.TeacherComment);

    [Fact]
    public async Task Teachers_review_the_ai_draft_and_return_it_to_the_student()
    {
        hub.RequireHub();
        var s = await SessionAsync("RV1");
        var t = s.Teacher.TeacherId;
        var returned = new TaskCompletionSource<WorkReturnedNotice>(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Ana.WorkReturned += n => returned.TrySetResult(n);

        var queue = await Use(r => r.QueueAsync(t, s.Session.LabSessionId, Ct));
        Assert.Equal((true, 3, 0, 0), (queue.SessionEnded, queue.Total, queue.Reviewed, queue.WaitingForAi));
        Assert.All(queue.Rows, r => Assert.Equal(ReviewState.NotStarted, r.State));
        Assert.Equal(s.AnaPrimes, queue.Rows.Single(r => r.StudentName == "Cruz, Ana" && r.ProblemCode == "111").SubmissionId);   // the final, not the wrong try

        // Ana's 111 starts from HASA Mentor's draft: 70% tests (14/14) + 30% quality of 20 points.
        var detail = await Use(r => r.OpenAsync(t, s.AnaPrimes, Ct));
        Assert.True(detail.GradeQuality);
        Assert.False(detail.QualityCapped);
        Assert.Equal("Clear and correct.", detail.Summary);
        Assert.All(detail.Criteria, c => Assert.Equal(c.Max - 1, c.Score));
        var rubricMax = detail.Criteria.Sum(c => c.Max);
        var aiQuality = rubricMax - detail.Criteria.Count;
        Assert.Equal(Math.Round(14m + aiQuality / (decimal)rubricMax * 6m, 2), detail.Scoring.Final);

        // The teacher raises one score, swaps the AI's line comment for their own, adds a comment, and approves.
        var first = detail.Criteria[0];
        var edited = DraftOf(detail) with
        {
            Scores = [.. detail.Criteria.Select(c => new ReviewScore(c.CriterionId, c == first ? c.Max : c.Score, c.Justification))],
            LineComments = [new ReviewLineComment(2, 2, LineCommentSeverity.Warning, "This loop checks every divisor; stop at the square root.", true)],
            TeacherComment = "Nice work, Ana.",
        };
        var scoring = await Use(r => r.SaveAsync(t, edited, approve: true, Ct));
        Assert.Equal(Math.Round(14m + (aiQuality + 1) / (decimal)rubricMax * 6m, 2), scoring.Final);
        detail = await Use(r => r.OpenAsync(t, s.AnaPrimes, Ct));
        Assert.Equal((ReviewState.Approved, first.Max), (detail.Row.State, detail.Criteria[0].Score));
        Assert.Equal("This loop checks every divisor; stop at the square root.", Assert.Single(detail.LineComments).Comment);

        // Audit (FR-T-34): the AI's own scores and comments are untouched, and its proposal is kept beside the final one.
        await hub.WithAccountsAsync(async (_, db) =>
        {
            var review = await db.SubmissionReviews.SingleAsync(r => r.SubmissionId == s.AnaPrimes);
            var eval = await db.AiEvaluations.Include(e => e.Scores).Include(e => e.LineComments).SingleAsync(e => e.AiEvaluationId == review.AiEvaluationId);
            Assert.Equal((decimal?)aiQuality, review.AiQualityScore);
            Assert.Equal((decimal?)aiQuality + 1, review.FinalQualityScore);
            Assert.Equal(aiQuality, eval.Scores.Sum(x => x.Score));
            Assert.Equal("Consider a clearer name.", Assert.Single(eval.LineComments).Comment);
            return true;
        });

        // Ben's 111 doesn't compile: feedback yes, quality points no. Ana's fill-in has no AI draft: the tests alone.
        var ben = await Use(r => r.OpenAsync(t, s.BenPrimes, Ct));
        Assert.True(ben.QualityCapped);
        Assert.Equal(0m, ben.Scoring.Final);
        var fill = await Use(r => r.OpenAsync(t, s.AnaFill, Ct));
        Assert.False(fill.GradeQuality);
        Assert.Null(fill.AiEvaluationId);
        Assert.Equal((10m, 10m, (decimal?)null), (fill.Scoring.Final, fill.Scoring.Max, fill.Scoring.Quality));

        // Return just Ana's 111; Ana hears about it at once.
        Assert.Equal(new ReturnResult(1, 0, 0), await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, [s.AnaPrimes], approveAll: false, Ct)));
        var notice = await returned.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        Assert.Equal((s.Session.LabSessionId, 1), (notice.LabSessionId, notice.ProblemCount));
        var refused = await Assert.ThrowsAsync<AccountException>(() => Use(r => r.SaveAsync(t, edited, approve: true, Ct)));
        Assert.Contains("already returned", refused.Message);

        // Approve all and return the rest.
        Assert.Equal(new ReturnResult(2, 0, 0), await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, null, approveAll: true, Ct)));
        queue = await Use(r => r.QueueAsync(t, s.Session.LabSessionId, Ct));
        Assert.Equal((3, 3), (queue.Reviewed, queue.Returned));

        // My Work: only Ana's own returned work, with the teacher's version.
        var work = Assert.Single(await s.Ana.GetMyWorkAsync(Ct));
        Assert.Equal(("Review RV1", 2), (work.ActivityTitle, work.Problems.Count));
        Assert.All(work.Problems, p => Assert.True(p.IsNew));
        Assert.Equal(scoring.Final + 10m, work.Total);
        var mine = await s.Ana.GetMyWorkDetailAsync(s.AnaPrimes, Ct);
        Assert.Equal((14m, 14m, scoring.Final, 20m), (mine.CorrectnessPoints, mine.CorrectnessMax, mine.FinalScore, mine.MaxScore));
        Assert.True(mine.AiAssisted);
        Assert.Equal("Nice work, Ana.", mine.TeacherComment);
        Assert.Equal(detail.Criteria.Count, mine.Criteria.Count);
        Assert.True(Assert.Single(mine.LineComments).ByTeacher);
        Assert.Contains("all(p % d", mine.Code);
        Assert.NotNull(mine.Tests);
        Assert.All(mine.Tests!.Tests.Where(x => !x.IsSample), x => Assert.Null(x.ExpectedOutput));   // hidden tests stay hidden
        var fillWork = await s.Ana.GetMyWorkDetailAsync(s.AnaFill, Ct);
        Assert.False(fillWork.AiAssisted);
        Assert.Empty(fillWork.Criteria);
        Assert.False((await s.Ana.GetMyWorkAsync(Ct))[0].Problems.Single(p => p.SubmissionId == s.AnaPrimes).IsNew);
        var notHers = await Assert.ThrowsAsync<HubClientException>(() => s.Ana.GetMyWorkDetailAsync(s.BenPrimes, Ct));
        Assert.Equal(ErrorCodes.NotFound, notHers.Code);

        // Another teacher sees none of it.
        var (other, _) = await hub.CreateTeacherAsync("RV1b");
        await Assert.ThrowsAsync<AccountException>(() => Use(r => r.OpenAsync(other.TeacherId, s.AnaPrimes, Ct)));
        await Assert.ThrowsAsync<AccountException>(() => Use(r => r.QueueAsync(other.TeacherId, s.Session.LabSessionId, Ct)));
    }

    [Fact]
    public async Task Students_ask_about_returned_work_and_teachers_answer()
    {
        hub.RequireHub();
        var s = await SessionAsync("RV2");
        var t = s.Teacher.TeacherId;
        var answered = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        s.Ana.ClarificationAnswered += id => answered.TrySetResult(id);
        var asked = 0;
        void OnAsked(int teacherId) { if (teacherId == t) Interlocked.Increment(ref asked); }
        hub.Services.GetRequiredService<LabEvents>().ClarificationRequested += OnAsked;
        try
        {
            // Nothing to ask about before it's returned.
            Assert.Equal(ErrorCodes.NotFound, (await Assert.ThrowsAsync<HubClientException>(() => s.Ana.ClarifyAsync(s.AnaPrimes, "Why?", Ct))).Code);
            await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, null, approveAll: true, Ct));

            await s.Ana.ClarifyAsync(s.AnaPrimes, "  Why did I lose a point for efficiency?  ", Ct);
            Assert.Equal(1, asked);
            Assert.Contains("hasn't answered", (await Assert.ThrowsAsync<HubClientException>(() => s.Ana.ClarifyAsync(s.AnaPrimes, "Hello?", Ct))).Message);
            Assert.Contains("1000", (await Assert.ThrowsAsync<HubClientException>(() => s.Ana.ClarifyAsync(s.AnaFill, new string('x', 1001), Ct))).Message);

            Assert.Equal(1, await Use(r => r.UnansweredAsync(t, Ct)));
            var item = Assert.Single(await Use(r => r.InboxAsync(t, Ct)));
            Assert.Equal(("Cruz, Ana", "Why did I lose a point for efficiency?", "Review RV2"), (item.StudentName, item.Message, item.ActivityTitle));
            Assert.Equal(1, (await Use(r => r.QueueAsync(t, s.Session.LabSessionId, Ct))).Rows.Single(r => r.SubmissionId == s.AnaPrimes).OpenClarifications);

            await Use(async r => { await r.ReplyAsync(t, item.ClarificationId, "Checking every divisor up to n is slow; see line 2.", Ct); return true; });
            Assert.Equal(s.AnaPrimes, await answered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct));
            Assert.Equal(0, await Use(r => r.UnansweredAsync(t, Ct)));
            Assert.True((await s.Ana.GetMyWorkAsync(Ct))[0].Problems.Single(p => p.SubmissionId == s.AnaPrimes).HasNewReply);
            var detail = await s.Ana.GetMyWorkDetailAsync(s.AnaPrimes, Ct);
            Assert.Equal("Checking every divisor up to n is slow; see line 2.", Assert.Single(detail.Clarifications).Reply);
            Assert.True(detail.CanAskClarification);
            Assert.False((await s.Ana.GetMyWorkAsync(Ct))[0].Problems.Single(p => p.SubmissionId == s.AnaPrimes).HasNewReply);

            var (other, _) = await hub.CreateTeacherAsync("RV2b");
            Assert.Empty(await Use(r => r.InboxAsync(other.TeacherId, Ct)));
            await Assert.ThrowsAsync<AccountException>(() => Use(async r => { await r.ReplyAsync(other.TeacherId, item.ClarificationId, "x", Ct); return true; }));
        }
        finally
        {
            hub.Services.GetRequiredService<LabEvents>().ClarificationRequested -= OnAsked;
        }
    }

    [Fact]
    public async Task Work_waiting_for_the_ai_is_skipped_until_the_teacher_grades_it_by_hand()
    {
        hub.RequireHub();
        var s = await SessionAsync("RV3", evaluate: false, end: false);
        var t = s.Teacher.TeacherId;
        // The AI is "busy": every program's final is Deferred, with its retry far off. Written as Deferred straight away, so the
        // Hub's own evaluation worker never sees a Queued job to pick up.
        await hub.WithAccountsAsync(async (_, db) =>
        {
            var sessionId = s.Session.LabSessionId;
            var activityId = await db.LabSessions.Where(x => x.LabSessionId == sessionId).Select(x => x.ActivityId).SingleAsync(Ct);
            var finals = (await db.Submissions
                    .Where(x => x.SessionStudent.LabSessionId == sessionId && x.Verdict != Verdict.Pending && x.Verdict != Verdict.SystemError
                                && x.Problem.ProblemType != ProblemType.FillBlanks)
                    .Select(x => new { x.SubmissionId, x.SessionStudentId, x.ProblemId, x.Score }).ToListAsync(Ct))
                .GroupBy(x => (x.SessionStudentId, x.ProblemId))
                .Select(g => g.OrderByDescending(x => x.Score).ThenByDescending(x => x.SubmissionId).First());
            foreach (var f in finals)
                db.AiEvaluations.Add(new AiEvaluation
                {
                    SubmissionId = f.SubmissionId,
                    RubricId = await RubricService.ResolveAsync(db, activityId, f.ProblemId, Ct),
                    Status = AiEvaluationStatus.Deferred,
                    QueuedAt = DateTime.UtcNow,
                    CompletedAt = DateTime.UtcNow.AddHours(1),
                });
            return await db.SaveChangesAsync(Ct);
        });

        // §13.9: no feedback during a session, even by calling the API directly from a seat in it.
        foreach (var call in new Func<Task>[]
                 {
                     () => s.Ana.GetMyWorkAsync(Ct), () => s.Ana.GetMyWorkDetailAsync(s.AnaPrimes, Ct), () => s.Ana.ClarifyAsync(s.AnaPrimes, "Why?", Ct),
                 })
            Assert.Contains("live session", (await Assert.ThrowsAsync<HubClientException>(call)).Message);

        // Not while students can still submit.
        var open = await Use(r => r.OpenAsync(t, s.AnaPrimes, Ct));
        Assert.Contains("End the session", (await Assert.ThrowsAsync<AccountException>(() => Use(r => r.SaveAsync(t, DraftOf(open), approve: true, Ct)))).Message);
        Assert.Contains("End the session", (await Assert.ThrowsAsync<AccountException>(() => Use(r => r.ReturnAsync(t, s.Session.LabSessionId, null, true, Ct)))).Message);
        await hub.WithServiceAsync<SessionService, bool>(async x => { await x.EndAsync(t, s.Session.LabSessionId, "done"); return true; });

        // Approve all returns the fill-in (never evaluated) and skips the two the AI hasn't done.
        Assert.Equal(new ReturnResult(1, 2, 0), await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, null, approveAll: true, Ct)));
        Assert.Equal(2, (await Use(r => r.QueueAsync(t, s.Session.LabSessionId, Ct))).WaitingForAi);

        // FR-T-33: the teacher grades Ana's 111 by hand: the rubric without AI scores; quality needs every score.
        var manual = await Use(r => r.OpenAsync(t, s.AnaPrimes, Ct));
        Assert.False(manual.GradeQuality);
        Assert.All(manual.Criteria, c => Assert.Null(c.Score));
        Assert.Contains("score", (await Assert.ThrowsAsync<AccountException>(() => Use(r => r.SaveAsync(t, DraftOf(manual) with { GradeQuality = true }, true, Ct)))).Message);
        var tooHigh = DraftOf(manual) with { GradeQuality = true, Scores = [.. manual.Criteria.Select(c => new ReviewScore(c.CriterionId, c.Max + 1, null))] };
        Assert.Contains("from 0 to", (await Assert.ThrowsAsync<AccountException>(() => Use(r => r.SaveAsync(t, tooHigh, true, Ct)))).Message);
        var badLine = DraftOf(manual) with { LineComments = [new ReviewLineComment(99, 99, LineCommentSeverity.Info, "?", true)] };
        Assert.Contains("lines 1 to", (await Assert.ThrowsAsync<AccountException>(() => Use(r => r.SaveAsync(t, badLine, true, Ct)))).Message);

        var scoring = await Use(r => r.SaveAsync(t, DraftOf(manual) with { TeacherComment = "Graded by hand: the AI PC was off." }, approve: false, Ct));
        Assert.Equal((20m, (decimal?)null), (scoring.Final, scoring.Quality));   // tests alone
        Assert.Equal(new ReturnResult(0, 0, 1), await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, [s.AnaPrimes], approveAll: false, Ct)));   // still a draft
        await Use(r => r.SaveAsync(t, DraftOf(manual) with { TeacherComment = "Graded by hand: the AI PC was off." }, approve: true, Ct));
        Assert.Equal(new ReturnResult(1, 0, 0), await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, [s.AnaPrimes], approveAll: false, Ct)));
        var mine = await s.Ana.GetMyWorkDetailAsync(s.AnaPrimes, Ct);
        Assert.Equal((20m, 20m, (decimal?)null, false), (mine.FinalScore, mine.MaxScore, mine.QualityPoints, mine.AiAssisted));
        Assert.Contains("final submission", (await Assert.ThrowsAsync<AccountException>(() =>
            Use(r => r.ReturnAsync(t, s.Session.LabSessionId, [s.AnaPrimes - 1], approveAll: false, Ct)))).Message);   // the wrong try isn't a final
    }

    [Fact]
    public async Task A_regenerated_draft_must_be_approved_again_and_nothing_returns_while_judging()
    {
        hub.RequireHub();
        var s = await SessionAsync("RV9");
        var t = s.Teacher.TeacherId;
        var open = await Use(r => r.OpenAsync(t, s.AnaPrimes, Ct));
        await Use(r => r.SaveAsync(t, DraftOf(open) with { TeacherComment = "Approved before Regenerate." }, approve: true, Ct));

        // Regenerate: the newer AI draft is what HASA Console shows, so the old approval no longer stands.
        await Evaluations.QueueAsync(t, s.Session.LabSessionId, [open.Row.SessionStudentId], regenerate: true, Ct);
        await DrainAsync();
        var again = await Use(r => r.OpenAsync(t, s.AnaPrimes, Ct));
        Assert.Equal((ReviewState.Draft, true), (again.Row.State, again.ReplacedByNewAi));
        Assert.Equal(new ReturnResult(0, 0, 1), await Use(r => r.ReturnAsync(t, s.Session.LabSessionId, [s.AnaPrimes], approveAll: false, Ct)));

        // A rubric a review was graded with is kept.
        var rubric = await hub.WithServiceAsync<RubricService, int>(r => r.SaveAsync(t, new RubricDraft(null, "Kept", 1, [new("Naming", "Clear names.", 4)])));
        await hub.WithAccountsAsync(async (_, db) =>
            await db.SubmissionReviews.Where(r => r.SubmissionId == s.AnaPrimes).ExecuteUpdateAsync(u => u.SetProperty(r => r.RubricId, rubric), Ct));
        Assert.Contains("kept for the record", (await Assert.ThrowsAsync<AccountException>(() =>
            hub.WithServiceAsync<RubricService, bool>(async r => { await r.DeleteAsync(t, rubric); return true; }))).Message);

        // A submission still being judged (e.g. a last-code submission sent as the session ended) may become a final.
        await hub.WithAccountsAsync(async (_, db) =>
        {
            var seat = await db.Submissions.Where(x => x.SubmissionId == s.BenPrimes).Select(x => x.SessionStudentId).SingleAsync(Ct);
            db.Submissions.Add(new Submission
            {
                SessionStudentId = seat, ProblemId = open.Row.ProblemId, LanguageId = LanguageId.Python, Verdict = Verdict.Pending, SubmittedAt = DateTime.UtcNow, SourceCode = "print(2)",
            });
            return await db.SaveChangesAsync(Ct);
        });
        Assert.Contains("still being judged", (await Assert.ThrowsAsync<AccountException>(() =>
            Use(r => r.ReturnAsync(t, s.Session.LabSessionId, null, approveAll: true, Ct)))).Message);
    }

    [Fact]
    public async Task My_work_is_for_signed_in_students_only()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("RV4");
        using var http = hub.Http();
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/mywork", Ct)).StatusCode);
        var login = await hub.LoginAsync("teacher-RV4", "Teacher123");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/mywork");
        request.Headers.Authorization = new("Bearer", login.AccessToken);
        var response = await http.SendAsync(request, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("for students", (await HubFixture.ErrorAsync(response)).Message);
    }
}
