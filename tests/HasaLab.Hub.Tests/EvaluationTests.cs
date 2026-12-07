using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Mentor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Hub.Tests;

/// <summary>Phase 10 (§13.7, FR-T-28–30, 36): AI settings, rubrics and the evaluation queue, with a fake AI.</summary>
[Collection(AiSettingsCollection.Name)]
public class EvaluationTests(HubFixture hub) : IAsyncLifetime
{
    /// <summary>A stand-in AI: answers, is down, or talks nonsense, as the test says.</summary>
    private sealed class FakeAi : IRubricEvaluator
    {
        public string Mode { get; set; } = "good";
        public int Calls;
        public string? LastUserMessage;
        public string Name => "Fake local AI";
        public string ModelId => "fake-coder:1b";
        public bool IsLocal => true;

        public Task<(string Json, int? InputTokens, int? OutputTokens)> EvaluateRawAsync(EvaluationRequest request, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Calls);
            LastUserMessage = EvaluationPrompt.UserMessage(request);
            if (Mode == "down") throw new MentorUnavailableException("The free AI isn't running at ai-pc:11434.");
            if (Mode == "nonsense") return Task.FromResult<(string, int?, int?)>(("I think the code is fine!", null, null));
            var criteria = string.Join(",", request.Criteria.Select(c =>
                $$"""{"criterion":"{{c.Name}}","score":{{c.MaxPoints - 1}},"maxScore":{{c.MaxPoints}},"justification":"Mostly good."}"""));
            return Task.FromResult<(string, int?, int?)>(($$"""
                {"criteria":[{{criteria}}],"summary":"Clear and correct.","strengths":["Good names"],
                 "improvements":[{"title":"Validate input","explanation":"Check for empty input.","line":1,"exampleSnippet":null}],
                 "lineComments":[{"startLine":1,"endLine":1,"severity":"Suggestion","comment":"Consider a clearer name."}]}
                """, 300, 120));
        }
    }

    private readonly FakeAi _ai = new();
    private EvaluationService Service => hub.Services.GetRequiredService<EvaluationService>();

    public ValueTask InitializeAsync()
    {
        Service.RouterFactory = _ => new EvaluationRouter([_ai]);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        Service.RouterFactory = EvaluationRouter.FromSettings;
        await hub.WithAccountsAsync(async (_, db) => { await AiSettings.SaveAsync(db, new AiSettings()); return true; });   // back to the defaults
    }

    private Task<AiSettings> SaveSettingsAsync(AiSettings settings) => hub.WithAccountsAsync((_, db) => AiSettings.SaveAsync(db, settings));

    /// <summary>Runs queued jobs until none is left (the background worker may take some of them).</summary>
    private async Task DrainAsync(int teacherId, int labSessionId)
    {
        for (var i = 0; i < 100; i++)
        {
            await Service.RunNextAsync(TestContext.Current.CancellationToken);
            var progress = await Service.ProgressAsync(teacherId, labSessionId);
            if (progress.Queued + progress.Running == 0) return;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        throw new TimeoutException("Evaluations didn't finish.");
    }

    /// <summary>A finished session: Ana solved 111 after a wrong try and 120 (fill-in); Ben's 111 doesn't compile.</summary>
    private async Task<(Teacher Teacher, LabSession Session, int Primes)> FinishedSessionAsync(string tag, int? rubricId = null, bool end = false)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [new ClassListRow(tag + "-1", "Cruz", "Ana", null), new ClassListRow(tag + "-2", "Reyes", "Ben", null)]));
        var (primes, fill) = await hub.WithAccountsAsync(async (_, db) => (
            (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("111-"))).ProblemId,
            (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("120-"))).ProblemId));
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "AI " + tag, 45, false, false, ShieldTrigger.OnAccepted,
                [new ActivityProblemDraft(primes, 20, [], rubricId), new ActivityProblemDraft(fill, 10, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        await hub.WithAccountsAsync(async (_, db) =>
        {
            var students = await db.Students.Where(s => s.SectionId == section.SectionId).OrderBy(s => s.StudentNumber).ToListAsync();
            var seats = students.Select(s => new SessionStudent { LabSessionId = session.LabSessionId, StudentId = s.StudentId, JoinedAt = DateTime.UtcNow }).ToList();
            db.SessionStudents.AddRange(seats);
            await db.SaveChangesAsync();
            Submission Sub(SessionStudent seat, int problem, Verdict verdict, decimal score, string code) => new()
            {
                SessionStudentId = seat.SessionStudentId, ProblemId = problem, LanguageId = LanguageId.Python, Verdict = verdict, Score = score,
                SubmittedAt = DateTime.UtcNow, SourceCode = code,
            };
            db.Submissions.AddRange(
                Sub(seats[0], primes, Verdict.WrongAnswer, 5, "print(2)"),
                Sub(seats[0], primes, Verdict.Accepted, 20, "n = int(input())\nprint(*[p for p in range(2, n + 1) if all(p % d for d in range(2, p))])"),
                Sub(seats[0], fill, Verdict.Accepted, 10, "{\"1\":\"nums[0]\"}"),
                Sub(seats[1], primes, Verdict.CompileError, 0, "print("));
            await db.SaveChangesAsync();
            return true;
        });
        if (end) await hub.WithServiceAsync<SessionService, bool>(async s => { await s.EndAsync(teacher.TeacherId, session.LabSessionId, "done"); return true; });
        return (teacher, session, primes);
    }

    [Fact]
    public async Task Settings_are_checked_and_never_hold_an_api_key()
    {
        hub.RequireHub();
        var saved = await SaveSettingsAsync(new AiSettings(LocalEndpoint: " http://ai-pc:11434 ", LocalModel: "qwen2.5-coder:14b", FeedbackLanguage: "Filipino",
            Trigger: EvaluationTrigger.Manual, CorrectnessWeight: 0.5m));
        Assert.Equal(("http://ai-pc:11434", 0.5m), (saved.LocalEndpoint, saved.QualityWeight));
        var loaded = await hub.WithAccountsAsync((_, db) => AiSettings.LoadAsync(db));
        Assert.Equal(saved, loaded);
        var json = await hub.WithAccountsAsync((_, db) => db.AppSettings.Where(a => a.Key == AiSettings.SettingKey).Select(a => a.Value).SingleAsync());
        Assert.DoesNotContain("key", json!, StringComparison.OrdinalIgnoreCase);
        await Assert.ThrowsAsync<AccountException>(() => SaveSettingsAsync(new AiSettings(LocalEndpoint: "ai-pc")));
        await Assert.ThrowsAsync<AccountException>(() => SaveSettingsAsync(new AiSettings(FeedbackLanguage: "Klingon")));
        await Assert.ThrowsAsync<AccountException>(() => SaveSettingsAsync(new AiSettings(CorrectnessWeight: 1.5m)));
    }

    [Fact]
    public async Task Teachers_build_their_own_rubrics_from_the_defaults()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("EV2");
        var list = await hub.WithServiceAsync<RubricService, IReadOnlyList<RubricSummary>>(r => r.ListAsync(teacher.TeacherId));
        var general = list.Single(r => r.IsDefault && r.Module is null);
        Assert.False(general.IsMine);
        Assert.True(general.MaxPoints > 0);

        await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<RubricService, int>(r => r.SaveAsync(teacher.TeacherId,
            new RubricDraft(general.RubricId, "Changed", null, general.Criteria))));   // defaults are read-only
        var copy = await hub.WithServiceAsync<RubricService, int>(r => r.CopyAsync(teacher.TeacherId, general.RubricId));
        var mine = await hub.WithServiceAsync<RubricService, int>(r => r.SaveAsync(teacher.TeacherId, new RubricDraft(copy, "OOP lab rubric", 2,
            [new("Encapsulation", "Private fields with accessors.", 10), new("Naming", "Java naming conventions.", 5)])));
        Assert.Equal(copy, mine);
        var saved = (await hub.WithServiceAsync<RubricService, IReadOnlyList<RubricSummary>>(r => r.ListAsync(teacher.TeacherId))).Single(r => r.RubricId == mine);
        Assert.Equal((true, 15, (byte?)2), (saved.IsMine, saved.MaxPoints, saved.Module));

        async Task<string> Refusal(RubricDraft d) => (await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<RubricService, int>(r => r.SaveAsync(teacher.TeacherId, d)))).Message;
        Assert.Contains("1 to 12 criteria", await Refusal(new RubricDraft(null, "Empty", null, [])));
        Assert.Contains("same name", await Refusal(new RubricDraft(null, "Twice", null, [new("A", "x", 3), new("a", "y", 3)])));
        Assert.Contains("1 to 20 points", await Refusal(new RubricDraft(null, "Big", null, [new("A", "x", 50)])));
        Assert.Contains("Describe", await Refusal(new RubricDraft(null, "Blank", null, [new("A", " ", 5)])));

        // Another teacher can't see or use it.
        var (other, _) = await hub.CreateTeacherAsync("EV2b");
        Assert.DoesNotContain(await hub.WithServiceAsync<RubricService, IReadOnlyList<RubricSummary>>(r => r.ListAsync(other.TeacherId)), r => r.RubricId == mine);
        await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<RubricService, bool>(async r => { await r.DeleteAsync(other.TeacherId, mine); return true; }));
        await hub.WithServiceAsync<RubricService, bool>(async r => { await r.DeleteAsync(teacher.TeacherId, mine); return true; });
    }

    [Fact]
    public async Task Final_submissions_are_evaluated_with_the_chosen_rubric_and_kept_as_drafts()
    {
        hub.RequireHub();
        await SaveSettingsAsync(new AiSettings(Trigger: EvaluationTrigger.Manual));
        var (teacherForRubric, _) = await hub.CreateTeacherAsync("EV3r");
        var (teacher, session, primes) = await FinishedSessionAsync("EV3");
        var rubric = await hub.WithServiceAsync<RubricService, int>(r => r.SaveAsync(teacher.TeacherId, new RubricDraft(null, "Primes rubric", 1,
            [new("Efficiency", "Avoids needless work.", 8), new("Naming", "Clear names.", 4)])));
        // Choosing the rubric on the activity is allowed even though the session already ran.
        var activityId = await hub.WithAccountsAsync((_, db) => db.LabSessions.Where(s => s.LabSessionId == session.LabSessionId).Select(s => s.ActivityId).SingleAsync());
        var draft = await hub.WithServiceAsync<ActivityService, ActivityDraft>(a => a.GetAsync(teacher.TeacherId, activityId));
        await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            draft with { Problems = [.. draft.Problems.Select(p => p.ProblemId == primes ? p with { RubricId = rubric } : p)] }));
        await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacherForRubric.TeacherId,
            draft with { ActivityId = null, Problems = [.. draft.Problems.Select(p => p with { RubricId = rubric })] })));   // not their rubric

        // Ana's accepted 111 and Ben's broken 111; the fill-in answer isn't evaluated.
        Assert.Equal(2, await Service.QueueAsync(teacher.TeacherId, session.LabSessionId));
        Assert.Equal(0, await Service.QueueAsync(teacher.TeacherId, session.LabSessionId));   // already queued
        await DrainAsync(teacher.TeacherId, session.LabSessionId);

        var progress = await Service.ProgressAsync(teacher.TeacherId, session.LabSessionId);
        Assert.Equal(2, progress.Drafted);
        var ana = progress.Rows.Single(r => r.StudentName == "Cruz, Ana");
        var ben = progress.Rows.Single(r => r.StudentName == "Reyes, Ben");
        Assert.Equal((10m, 12m, "111"), (ana.QualityPoints, ana.QualityMax, ana.ProblemCode));   // 7 + 3 of 8 + 4
        Assert.Equal(0m, ben.QualityPoints);   // no test passed: feedback yes, quality points no (§13.7.2)
        Assert.DoesNotContain("Cruz", _ai.LastUserMessage!);   // nothing that identifies the student (NFR-14)
        Assert.DoesNotContain("Reyes", _ai.LastUserMessage);
        Assert.DoesNotContain("EV3-", _ai.LastUserMessage);

        var detail = await Service.DetailAsync(teacher.TeacherId, ana.AiEvaluationId);
        Assert.Equal([("Efficiency", 7m, 8), ("Naming", 3m, 4)], detail.Criteria.Select(c => (c.Criterion, c.Score, c.Max)));
        Assert.Equal(("Clear and correct.", "fake-coder:1b"), (detail.Summary, detail.ModelId));
        Assert.Equal(["Good names"], detail.Strengths);
        Assert.Equal(1, Assert.Single(detail.LineComments).StartLine);
        Assert.Contains("all(p % d", detail.Code);

        // Regenerate makes a fresh draft; another teacher can't see any of it.
        Assert.Equal(1, await Service.QueueAsync(teacher.TeacherId, session.LabSessionId, [ana.SessionStudentId], regenerate: true));
        await DrainAsync(teacher.TeacherId, session.LabSessionId);
        var (other, _) = await hub.CreateTeacherAsync("EV3b");
        await Assert.ThrowsAsync<AccountException>(() => Service.ProgressAsync(other.TeacherId, session.LabSessionId));
        await Assert.ThrowsAsync<AccountException>(() => Service.DetailAsync(other.TeacherId, ana.AiEvaluationId));

        var usage = await Service.UsageAsync(teacher.TeacherId);
        Assert.Equal((3, 3, 0), (usage.Completed, usage.Local, usage.Cloud));
    }

    [Fact]
    public async Task No_ai_defers_the_work_and_nonsense_needs_a_person()
    {
        hub.RequireHub();
        await SaveSettingsAsync(new AiSettings(Trigger: EvaluationTrigger.Manual));
        var (teacher, session, _) = await FinishedSessionAsync("EV4");
        _ai.Mode = "down";
        await Service.QueueAsync(teacher.TeacherId, session.LabSessionId);
        await DrainAsync(teacher.TeacherId, session.LabSessionId);
        var progress = await Service.ProgressAsync(teacher.TeacherId, session.LabSessionId);
        Assert.Equal(2, progress.Deferred);
        Assert.All(progress.Rows, r => Assert.Contains("isn't running", r.Note));

        // Deferred jobs are tried again after a while; make them due now, with an AI that talks nonsense.
        await hub.WithAccountsAsync(async (_, db) => await db.AiEvaluations.Where(e => e.Status == AiEvaluationStatus.Deferred)
            .ExecuteUpdateAsync(u => u.SetProperty(e => e.CompletedAt, DateTime.UtcNow.AddMinutes(-5))));
        _ai.Mode = "nonsense";
        for (var i = 0; i < 4; i++) await Service.RunNextAsync(TestContext.Current.CancellationToken);
        progress = await Service.ProgressAsync(teacher.TeacherId, session.LabSessionId);
        Assert.Equal(2, progress.NeedsReview);
        Assert.Contains("even after a retry", progress.Rows[0].Note);
        Assert.Equal(2, (await Service.UsageAsync(teacher.TeacherId)).NeedsReview);
        _ai.Mode = "good";

        // AI off: nothing runs.
        await SaveSettingsAsync(new AiSettings(Mode: MentorMode.Off, Trigger: EvaluationTrigger.Manual));
        Assert.False(await Service.RunNextAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ending_a_session_queues_its_evaluations_by_default()
    {
        hub.RequireHub();
        await SaveSettingsAsync(new AiSettings());   // trigger: after the session
        var (teacher, session, primes) = await FinishedSessionAsync("EV5", end: true);
        for (var i = 0; i < 50 && (await Service.ProgressAsync(teacher.TeacherId, session.LabSessionId)).Rows.Count < 2; i++)
            await Task.Delay(100, TestContext.Current.CancellationToken);
        await DrainAsync(teacher.TeacherId, session.LabSessionId);
        Assert.Equal(2, (await Service.ProgressAsync(teacher.TeacherId, session.LabSessionId)).Drafted);

        // Ben's last code, sent when the session ended (FR-T-17), is judged after the queue was built: it's queued when judged.
        var late = await hub.WithAccountsAsync(async (_, db) =>
        {
            var seat = await db.SessionStudents.Where(s => s.LabSessionId == session.LabSessionId).OrderByDescending(s => s.SessionStudentId).FirstAsync();
            var sub = new Submission
            {
                SessionStudentId = seat.SessionStudentId, ProblemId = primes, LanguageId = LanguageId.Python, Verdict = Verdict.WrongAnswer, Score = 8,
                SubmittedAt = DateTime.UtcNow, SourceCode = "print(2, 3)",
            };
            db.Submissions.Add(sub);
            await db.SaveChangesAsync();
            return (sub.SubmissionId, seat.SessionStudentId);
        });
        hub.Services.GetRequiredService<LabEvents>().RaiseSubmissionJudged(
            new JudgedInfo(session.LabSessionId, late.SessionStudentId, "Reyes, Ben", primes, "Primes", Verdict.WrongAnswer, 8, 20));
        for (var i = 0; i < 50 && !await hub.WithAccountsAsync((_, db) => db.AiEvaluations.AnyAsync(e => e.SubmissionId == late.SubmissionId)); i++)
            await Task.Delay(100, TestContext.Current.CancellationToken);
        await DrainAsync(teacher.TeacherId, session.LabSessionId);
        Assert.Equal(3, (await Service.ProgressAsync(teacher.TeacherId, session.LabSessionId)).Drafted);
    }
}
