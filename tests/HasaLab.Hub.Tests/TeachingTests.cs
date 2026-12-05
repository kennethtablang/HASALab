using HasaLab.Core.Content;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Judge;
using HasaLab.Judge.Assembly;
using HasaLab.Protocol;
using HasaLab.Student.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Hub.Tests;

/// <summary>The teacher side that HASA Console is built on: sections, activities, the problem bank, gradebooks, the live monitor.</summary>
public class TeachingTests(HubFixture hub) : IAsyncLifetime
{
    private readonly List<HubClient> _clients = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    private Task<T> Use<TService, T>(Func<TService, Task<T>> action) where TService : notnull => hub.WithServiceAsync(action);

    private Task<(int Hello, int Casting)> ProblemIdsAsync() =>
        hub.WithAccountsAsync(async (_, db) => (
            (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId,
            (await db.Problems.SingleAsync(p => p.ExternalKey == "213-media-library-casting")).ProblemId));

    private static ActivityDraft Draft(string title, params ActivityProblemDraft[] problems) =>
        new(null, title, 45, false, false, ShieldTrigger.OnAccepted, problems);

    private async Task<HubClient> SignedInStudentAsync(Section section, string number)
    {
        var ct = TestContext.Current.CancellationToken;
        var client = new HubClient("PC-" + number, "0.5.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        await client.ProbeAsync(hub.Server.BaseAddress, ct);
        await client.RegisterAsync(new RegisterRequest(number, "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), ct);
        await client.LoginAsync(number, "secret123", ct);
        await client.ConnectAsync(ct);
        return client;
    }

    // ── Sections ──────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Sections_count_class_list_registered_and_pending_students()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("CT1");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [new ClassListRow("T1-1", "Cruz", "Ana", "M"), new ClassListRow("T1-2", "Reyes", "Ben", null)]));
        await SignedInStudentAsync(section, "T1-1");                                                  // on the list → active
        await hub.WithAccountsAsync((a, _) => a.RegisterStudentAsync(hub.Registration("T1-9", section.EnrollmentCode)));  // not on it → pending

        var summary = Assert.Single(await Use<ClassroomService, List<SectionSummary>>(c => c.ListSectionsAsync(teacher.TeacherId)));
        Assert.Equal((section.Code, 3, 1, 1), (summary.Code, summary.StudentCount, summary.RegisteredCount, summary.PendingCount));

        var roster = await Use<ClassroomService, List<RosterRow>>(c => c.RosterAsync(teacher.TeacherId, section.SectionId));
        Assert.Equal(["Cruz, Ana M.", "Reyes, Ben"], roster.Where(r => r.Status != AccountStatus.Pending).Select(r => r.Name));
        Assert.Equal(("T1-1", AccountStatus.Active), (roster[0].Username, roster[0].Status));
        Assert.Null(roster.Single(r => r.StudentNumber == "T1-2").Username);

        var (other, _) = await hub.CreateTeacherAsync("CT1b");
        await Assert.ThrowsAsync<AccountException>(() => Use<ClassroomService, List<RosterRow>>(c => c.RosterAsync(other.TeacherId, section.SectionId)));
    }

    // ── Activities ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Activities_are_saved_listed_and_read_back()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("CT2");
        var (hello, casting) = await ProblemIdsAsync();

        var id = await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, Draft("  Lab 1  ",
            new ActivityProblemDraft(hello, 10, []), new ActivityProblemDraft(casting, 25, [LanguageId.Java, LanguageId.Python]))));

        var read = await Use<ActivityService, ActivityDraft>(a => a.GetAsync(teacher.TeacherId, id));
        Assert.Equal(("Lab 1", 45, false), (read.Title, read.DurationMinutes, read.ProblemsLocked));
        Assert.Equal([(hello, 10m), (casting, 25m)], read.Problems.Select(p => (p.ProblemId, p.Points)));
        Assert.Empty(read.Problems[0].Languages);                                   // every language
        Assert.Equal([LanguageId.Java, LanguageId.Python], read.Problems[1].Languages);

        var listed = Assert.Single(await Use<ActivityService, List<ActivitySummary>>(a => a.ListAsync(teacher.TeacherId)));
        Assert.Equal((id, 2, 35m, 0), (listed.ActivityId, listed.ProblemCount, listed.TotalPoints, listed.SessionCount));

        // Editing replaces the problem list
        await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, read with { Problems = [new ActivityProblemDraft(casting, 30, [])] }));
        var edited = await Use<ActivityService, ActivityDraft>(a => a.GetAsync(teacher.TeacherId, id));
        Assert.Equal([(casting, 30m)], edited.Problems.Select(p => (p.ProblemId, p.Points)));

        // Another teacher can't see it
        var (other, _) = await hub.CreateTeacherAsync("CT2b");
        await Assert.ThrowsAsync<AccountException>(() => Use<ActivityService, ActivityDraft>(a => a.GetAsync(other.TeacherId, id)));
    }

    [Fact]
    public async Task Invalid_activities_are_refused_with_a_reason()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("CT3");
        var (hello, casting) = await ProblemIdsAsync();
        async Task<string> Refusal(ActivityDraft d) =>
            (await Assert.ThrowsAsync<AccountException>(() => Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, d)))).Message;

        Assert.Equal("Give the activity a title.", await Refusal(Draft(" ", new ActivityProblemDraft(hello, 10, []))));
        Assert.Equal("Add at least one problem.", await Refusal(Draft("Lab")));
        Assert.Equal("A problem is in the list twice.", await Refusal(Draft("Lab", new ActivityProblemDraft(hello, 10, []), new ActivityProblemDraft(hello, 5, []))));
        Assert.Contains("must be more than 0", await Refusal(Draft("Lab", new ActivityProblemDraft(hello, 0, []))));
        Assert.EndsWith("isn't available in C.", await Refusal(Draft("Lab", new ActivityProblemDraft(casting, 10, [LanguageId.C]))));
        Assert.Contains("between 1 and", await Refusal(Draft("Lab", new ActivityProblemDraft(hello, 10, [])) with { DurationMinutes = 0 }));
        Assert.Contains("no longer exists", await Refusal(Draft("Lab", new ActivityProblemDraft(999_999, 10, []))));
    }

    [Fact]
    public async Task Activities_used_in_a_session_keep_their_problems()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("CT4");
        var (hello, casting) = await ProblemIdsAsync();
        var id = await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, Draft("Lab", new ActivityProblemDraft(hello, 10, []))));
        await Use<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, id, section.SectionId));

        var draft = await Use<ActivityService, ActivityDraft>(a => a.GetAsync(teacher.TeacherId, id));
        Assert.True(draft.ProblemsLocked);

        // Title, time limit and policies may still change…
        await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, draft with { Title = "Lab (renamed)", DurationMinutes = 60, AllowExternalPaste = true }));
        // …problems and points may not.
        var e = await Assert.ThrowsAsync<AccountException>(() => Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            draft with { Problems = [new ActivityProblemDraft(hello, 20, [])] })));
        Assert.StartsWith("This activity was already used in a session", e.Message);
        await Assert.ThrowsAsync<AccountException>(() => Use<ActivityService, int>(async a => { await a.DeleteAsync(teacher.TeacherId, id); return 0; }));

        // A duplicate is a fresh, editable copy.
        var copy = await Use<ActivityService, int>(a => a.DuplicateAsync(teacher.TeacherId, id));
        var copied = await Use<ActivityService, ActivityDraft>(a => a.GetAsync(teacher.TeacherId, copy));
        Assert.Equal(("Lab (renamed) (copy)", false, 60), (copied.Title, copied.ProblemsLocked, copied.DurationMinutes));
        await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, copied with { Problems = [new ActivityProblemDraft(casting, 20, [])] }));
        await Use<ActivityService, int>(async a => { await a.DeleteAsync(teacher.TeacherId, copy); return 0; });
        Assert.Single(await Use<ActivityService, List<ActivitySummary>>(a => a.ListAsync(teacher.TeacherId)));
    }

    // ── Problem bank ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_problem_bank_lists_problems_and_shows_hidden_tests_to_teachers()
    {
        hub.RequireHub();
        var list = await Use<ProblemCatalog, List<ProblemSummary>>(c => c.ListAsync());
        Assert.True(list.Count >= 40);
        var hello = list.Single(p => p.Code == "101");
        Assert.Equal(("Hello, HASA!", DifficultyLevel.SuperEasy, ProblemType.WriteProgram), (hello.Title, hello.Difficulty, hello.Type));
        Assert.Contains(LanguageId.Python, hello.Languages);
        Assert.True(hello.TestCount > hello.SampleCount && hello.SampleCount > 0);

        var detail = await Use<ProblemCatalog, ProblemDetail>(c => c.GetAsync(hello.ProblemId));
        Assert.Contains(detail.Tests, t => !t.IsSample && t.ExpectedOutput is not null);
        Assert.Contains(LanguageId.Python, detail.LanguagesWithReference);
        Assert.Contains("greet", detail.StatementMarkdown);
    }

    [Fact]
    public async Task Validation_judges_every_reference_solution_on_every_test()
    {
        hub.RequireHub();
        var runners = hub.Services.GetRequiredService<RunnerFactory>();
        Assert.SkipUnless(runners.Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var (hello, _) = await ProblemIdsAsync();

        var validation = await Use<ProblemCatalog, ProblemValidation>(c => c.ValidateAsync(hello));

        Assert.True(validation.IsValid, string.Join("; ", validation.Languages.Select(l => $"{l.Language}: {l.Outcome} {l.Detail}")));
        var python = validation.Languages.Single(l => l.Language == LanguageId.Python);
        Assert.Equal(ValidationOutcome.Passed, python.Outcome);
        Assert.Equal(python.Total, python.Passed);
        Assert.All(validation.Languages, l => Assert.Equal(runners.Get(l.Language).IsAvailable, l.Outcome != ValidationOutcome.CompilerMissing));
    }

    [Theory]
    [InlineData("101-hello-hasa", 5, "101")]
    [InlineData("custom-problem", 7, "#7")]
    [InlineData(null, 9, "#9")]
    public void Problem_codes_come_from_the_bank_key(string? key, int id, string code) => Assert.Equal(code, ProblemCatalog.CodeOf(key, id));

    // ── Session: gradebook and live monitor ─────────────────────────────────────────

    [Fact]
    public async Task The_gradebook_and_the_monitor_follow_a_session()
    {
        hub.RequireHub();
        var runners = hub.Services.GetRequiredService<RunnerFactory>();
        Assert.SkipUnless(runners.Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var ct = TestContext.Current.CancellationToken;
        var (teacher, section) = await hub.CreateTeacherAsync("CT5");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [new ClassListRow("T5-1", "Cruz", "Ana", null), new ClassListRow("T5-2", "=cmd|' /C calc'!A0", "Ben", null)]));
        var (hello, casting) = await ProblemIdsAsync();
        var activityId = await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            Draft("Lab 5", new ActivityProblemDraft(hello, 10, []), new ActivityProblemDraft(casting, 25, []))));
        var session = await Use<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activityId, section.SectionId));

        var current = await Use<GradebookService, SessionSummary?>(g => g.CurrentSessionAsync(teacher.TeacherId));
        Assert.Equal((session.LabSessionId, LabSessionStatus.Live, "Lab 5"), (current!.LabSessionId, current.Status, current.ActivityTitle));

        // Events HASA Console follows
        var events = hub.Services.GetRequiredService<LabEvents>();
        var joinedSeat = new TaskCompletionSource<SeatInfo>();
        var activeProblem = new TaskCompletionSource<int?>();
        var judged = new List<JudgedInfo>();
        void OnJoined(int s, SeatInfo seat) { if (s == session.LabSessionId) joinedSeat.TrySetResult(seat); }
        void OnActive(int s, int _, int? p) { if (s == session.LabSessionId && p is not null) activeProblem.TrySetResult(p); }
        void OnJudged(JudgedInfo j) { if (j.LabSessionId == session.LabSessionId) lock (judged) judged.Add(j); }
        events.StudentJoined += OnJoined;
        events.ActiveProblemChanged += OnActive;
        events.SubmissionJudged += OnJudged;
        try
        {
            var ana = await SignedInStudentAsync(section, "T5-1");
            ana.ActiveProblem = () => hello;
            await ana.JoinSessionAsync(session.SessionPin, ct);
            Assert.Equal("T5-1", (await joinedSeat.Task.WaitAsync(TimeSpan.FromSeconds(10), ct)).StudentNumber);
            Assert.Equal(hello, await activeProblem.Task.WaitAsync(TimeSpan.FromSeconds(15), ct));   // first heartbeat

            var reference = await hub.WithAccountsAsync(async (_, db) =>
                (await db.ProblemLanguages.SingleAsync(l => l.ProblemId == hello && l.LanguageId == LanguageId.Python)).ReferenceSolution!);
            await SubmitAndWaitAsync(ana, new SubmitRequest(hello, LanguageId.Python, "print('nope')\n"));
            await SubmitAndWaitAsync(ana, new SubmitRequest(hello, LanguageId.Python, reference));
            // The student gets VerdictReady just before the event is raised: wait for the event too.
            for (var i = 0; i < 50 && judged.Count < 2; i++) await Task.Delay(100, ct);
            lock (judged) Assert.Equal([Verdict.WrongAnswer, Verdict.Accepted], judged.Select(j => j.Verdict));

            var monitor = await Use<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId));
            Assert.Equal([hello, casting], monitor.Problems.Select(p => p.ProblemId));
            var seat = monitor.Seats.Single(s => s.StudentNumber == "T5-1");
            Assert.Equal((SeatState.Online, hello, 1, 2, 10m, Verdict.Accepted), (seat.State, seat.ActiveProblemId, seat.Solved, seat.Attempts, seat.Score, seat.LastVerdict));
            Assert.Equal("PC-T5-1", seat.MachineName);
            Assert.Equal(SeatState.NotJoined, monitor.Seats.Single(s => s.StudentNumber == "T5-2").State);

            var book = await Use<GradebookService, Gradebook>(g => g.GetAsync(teacher.TeacherId, session.LabSessionId));
            Assert.Equal(35m, book.MaxTotal);
            var row = book.Rows.Single(r => r.StudentNumber == "T5-1");
            Assert.Equal((10m, 2, true, LanguageId.Python), (row.Cells[0].BestScore, row.Cells[0].Attempts, row.Cells[0].Solved, row.Cells[0].Language));
            Assert.Equal((null, 0), (row.Cells[1].BestScore, row.Cells[1].Attempts));
            Assert.Equal((10m, true), (row.Total, row.Joined));
            Assert.False(book.Rows.Single(r => r.StudentNumber == "T5-2").Joined);

            var csv = book.ToCsv().Split(Environment.NewLine);
            Assert.Equal("Student No.,Name,\"101 Hello, HASA! (10)\",101 attempts,213 Media Library (25),213 attempts,Total (35),Status", csv[0]);
            Assert.Contains("T5-1,\"Cruz, Ana\",10,2,,0,10,joined", csv);
            Assert.Contains(csv, line => line.StartsWith("T5-2,\"'=cmd|' /C calc'!A0, Ben\"") && line.EndsWith(",0,absent"));   // no formula injection

            // Disconnecting shows as offline
            await ana.DisposeAsync();
            _clients.Remove(ana);
            await Task.Delay(500, ct);
            monitor = await Use<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId));
            Assert.Equal(SeatState.Offline, monitor.Seats.Single(s => s.StudentNumber == "T5-1").State);
        }
        finally
        {
            events.StudentJoined -= OnJoined;
            events.ActiveProblemChanged -= OnActive;
            events.SubmissionJudged -= OnJudged;
        }

        var sessions = await Use<GradebookService, List<SessionSummary>>(g => g.ListSessionsAsync(teacher.TeacherId));
        Assert.Equal((session.LabSessionId, 1), (Assert.Single(sessions).LabSessionId, sessions[0].Joined));
    }

    // ── Problem editor and .hasa packages ───────────────────────────────────────────

    private const string GoodSum = "a, b = map(int, input().split())\nprint(a + b)\n";

    private async Task<ProblemDraft> NewSumProblemAsync(string title, string reference = GoodSum)
    {
        var topic = await hub.WithAccountsAsync(async (_, db) => (await db.Topics.SingleAsync(t => t.Code == "P3")).TopicId);
        return new ProblemDraft(null, title, topic, DifficultyLevel.SuperEasy, 3, ProblemType.WriteProgram, 1000, 256,
            CompareMode.IgnoreTrailingWhitespace, "Read two integers and print their sum.",
            [new LanguageDraft(LanguageId.Python, "# your code\n", null, reference)],
            [new TestDraft("1 2\n", "3\n", true, 1), new TestDraft("20 22\n", "42\n", false, 1), new TestDraft("-5 5\n", "0\n", false, 2)]);
    }

    private Task<int> SaveProblemAsync(int teacherId, ProblemDraft draft) => Use<ProblemEditor, int>(e => e.SaveAsync(teacherId, draft));
    private Task<ProblemDraft> GetProblemAsync(int teacherId, int id) => Use<ProblemEditor, ProblemDraft>(e => e.GetAsync(teacherId, id));

    [Fact]
    public async Task New_problems_are_drafts_until_validation_publishes_them()
    {
        hub.RequireHub();
        Assert.SkipUnless(hub.Services.GetRequiredService<RunnerFactory>().Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var (teacher, _) = await hub.CreateTeacherAsync("CT6");

        // A wrong reference solution: saved, but publishing is refused.
        var id = await SaveProblemAsync(teacher.TeacherId, await NewSumProblemAsync("Sum (CT6)", "print(0)\n"));
        var saved = await GetProblemAsync(teacher.TeacherId, id);
        Assert.Equal((ProblemAccess.Editable, false, false, $"#{id}"), (saved.Access, saved.IsPublished, saved.JudgingLocked, saved.Code));
        Assert.Equal(["1 2\n", "20 22\n", "-5 5\n"], saved.Tests.Select(t => t.Input));
        Assert.Equal([true, false, false], saved.Tests.Select(t => t.IsSample));
        Assert.Equal(2, saved.Tests[2].Weight);

        // Drafts can't go into activities.
        var e = await Assert.ThrowsAsync<AccountException>(() => Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, Draft("Lab", new ActivityProblemDraft(id, 10, [])))));
        Assert.Contains("is a draft", e.Message);

        var refused = await Use<ProblemEditor, PublishResult>(x => x.PublishAsync(teacher.TeacherId, id));
        Assert.False(refused.Published);
        Assert.Equal(ValidationOutcome.Failed, Assert.Single(refused.Validation.Languages).Outcome);

        // Fixed: publishes.
        await SaveProblemAsync(teacher.TeacherId, saved with { Languages = [saved.Languages[0] with { Solution = GoodSum }] });
        Assert.True((await Use<ProblemEditor, PublishResult>(x => x.PublishAsync(teacher.TeacherId, id))).Published);
        await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, Draft("Lab", new ActivityProblemDraft(id, 10, []))));

        // Statement and starter edits keep it published; a test change makes it a draft again.
        var published = await GetProblemAsync(teacher.TeacherId, id);
        await SaveProblemAsync(teacher.TeacherId, published with { StatementMarkdown = "Print the **sum**.", Languages = [published.Languages[0] with { Starter = "" }] });
        Assert.True((await GetProblemAsync(teacher.TeacherId, id)).IsPublished);
        await SaveProblemAsync(teacher.TeacherId, published with { Tests = [.. published.Tests, new TestDraft("0 0\n", "0\n", false, 1)] });
        var edited = await GetProblemAsync(teacher.TeacherId, id);
        Assert.Equal((false, 4), (edited.IsPublished, edited.Tests.Count));

        var listed = (await Use<ProblemCatalog, List<ProblemSummary>>(c => c.ListAsync())).Single(p => p.ProblemId == id);
        Assert.Equal((false, false, "By Teacher CT6"), (listed.IsPublished, listed.IsBundled, listed.Origin));
    }

    [Fact]
    public async Task Invalid_problems_are_refused_with_a_reason()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("CT7");
        var good = await NewSumProblemAsync("Sum (CT7)");
        async Task<string> Refusal(ProblemDraft d) =>
            (await Assert.ThrowsAsync<AccountException>(() => SaveProblemAsync(teacher.TeacherId, d))).Message;

        Assert.Equal("Give the problem a title.", await Refusal(good with { Title = "  " }));
        Assert.Equal("Pick the topic this problem practises.", await Refusal(good with { TopicId = 999_999 }));
        Assert.StartsWith("Write the problem statement", await Refusal(good with { StatementMarkdown = "" }));
        Assert.StartsWith("The time limit must be between", await Refusal(good with { TimeLimitMs = 50 }));
        Assert.StartsWith("The memory limit must be between", await Refusal(good with { MemoryLimitMb = 4096 }));
        Assert.StartsWith("Write the Python fill-in template", await Refusal(good with { Type = ProblemType.FillBlanks }));
        Assert.StartsWith("Predict-the-output problems", await Refusal(good with { Type = ProblemType.PredictOutput }));
        Assert.Equal("Offer the problem in at least one language.", await Refusal(good with { Languages = [] }));
        Assert.Equal("A language is in the list twice.", await Refusal(good with { Languages = [good.Languages[0], good.Languages[0]] }));
        Assert.StartsWith("A fix-the-bug problem needs the buggy code", await Refusal(good with { Type = ProblemType.FixBug, Languages = [good.Languages[0] with { Starter = "" }] }));
        Assert.Equal("Add at least one test case.", await Refusal(good with { Tests = [] }));
        Assert.StartsWith("Mark at least one test as a sample", await Refusal(good with { Tests = [good.Tests[1]] }));
        Assert.StartsWith("At least one test needs an expected output", await Refusal(good with { Tests = [new TestDraft("1\n", null, true, 1)] }));
        Assert.StartsWith("Test 2: the weight", await Refusal(good with { Tests = [good.Tests[0], good.Tests[1] with { Weight = 0 }] }));
    }

    [Fact]
    public async Task Bank_and_other_teachers_problems_are_read_only_but_can_be_duplicated()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("CT8");
        var (other, _) = await hub.CreateTeacherAsync("CT8b");
        var (_, casting) = await ProblemIdsAsync();

        var bank = await GetProblemAsync(teacher.TeacherId, casting);
        Assert.Equal((ProblemAccess.Bundled, true, "213"), (bank.Access, bank.IsPublished, bank.Code));
        Assert.Contains("can't be edited", (await Assert.ThrowsAsync<AccountException>(() => SaveProblemAsync(teacher.TeacherId, bank with { Title = "Mine" }))).Message);

        var copyId = await Use<ProblemEditor, int>(e => e.DuplicateAsync(teacher.TeacherId, casting));
        var copy = await GetProblemAsync(teacher.TeacherId, copyId);
        Assert.Equal(("Media Library (copy)", ProblemAccess.Editable, false), (copy.Title, copy.Access, copy.IsPublished));
        Assert.Equal(bank.Tests, copy.Tests);
        Assert.Equal(bank.Languages, copy.Languages);   // harness and reference solutions included
        Assert.Contains(copy.Languages, l => l.Harness is not null);

        // Another teacher sees it as read-only and can't delete it.
        Assert.Equal(ProblemAccess.NotYours, (await GetProblemAsync(other.TeacherId, copyId)).Access);
        await Assert.ThrowsAsync<AccountException>(() => SaveProblemAsync(other.TeacherId, copy with { Title = "Taken" }));
        await Assert.ThrowsAsync<AccountException>(() => Use<ProblemEditor, int>(async e => { await e.DeleteAsync(other.TeacherId, copyId); return 0; }));

        await Use<ProblemEditor, int>(async e => { await e.DeleteAsync(teacher.TeacherId, copyId); return 0; });
        await Assert.ThrowsAsync<AccountException>(() => GetProblemAsync(teacher.TeacherId, copyId));
    }

    [Fact]
    public async Task Judging_is_locked_once_students_have_submitted()
    {
        hub.RequireHub();
        Assert.SkipUnless(hub.Services.GetRequiredService<RunnerFactory>().Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var ct = TestContext.Current.CancellationToken;
        var (teacher, section) = await hub.CreateTeacherAsync("CT9");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow("T9-1", "Cruz", "Ana", null)]));
        var id = await SaveProblemAsync(teacher.TeacherId, await NewSumProblemAsync("Sum (CT9)"));
        Assert.True((await Use<ProblemEditor, PublishResult>(x => x.PublishAsync(teacher.TeacherId, id))).Published);
        var activity = await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, Draft("Lab 9", new ActivityProblemDraft(id, 10, []))));
        var session = await Use<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));

        var ana = await SignedInStudentAsync(section, "T9-1");
        await ana.JoinSessionAsync(session.SessionPin, ct);
        await SubmitAndWaitAsync(ana, new SubmitRequest(id, LanguageId.Python, GoodSum));

        var draft = await GetProblemAsync(teacher.TeacherId, id);
        Assert.True(draft.JudgingLocked);
        await SaveProblemAsync(teacher.TeacherId, draft with { StatementMarkdown = "Clearer wording." });   // still allowed
        async Task<string> Refusal(ProblemDraft d) => (await Assert.ThrowsAsync<AccountException>(() => SaveProblemAsync(teacher.TeacherId, d))).Message;
        Assert.StartsWith("Students have already submitted", await Refusal(draft with { Tests = [.. draft.Tests.Take(2)] }));
        Assert.StartsWith("Students have already submitted", await Refusal(draft with { TimeLimitMs = 2000 }));
        Assert.StartsWith("Students have already submitted", await Refusal(draft with { CompareMode = CompareMode.Exact }));
        Assert.Contains("worked on this problem", (await Assert.ThrowsAsync<AccountException>(() =>
            Use<ProblemEditor, int>(async e => { await e.DeleteAsync(teacher.TeacherId, id); return 0; }))).Message);

        var copy = await Use<ProblemEditor, int>(e => e.DuplicateAsync(teacher.TeacherId, id));
        Assert.False((await GetProblemAsync(teacher.TeacherId, copy)).JudgingLocked);
    }

    [Fact]
    public async Task Problems_travel_as_hasa_packages()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("CT10");
        var (_, casting) = await ProblemIdsAsync();
        var original = await GetProblemAsync(teacher.TeacherId, casting);

        var package = await Use<ProblemEditor, ProblemPackage>(e => e.ExportAsync(teacher.TeacherId, casting));
        using var file = new MemoryStream();
        HasaArchive.Write(package, file);
        file.Position = 0;
        var read = HasaArchive.Read(file);
        Assert.Equal((213, "O13", "Media Library"), (read.Id, read.TopicCode, read.Title));

        var imported = await Use<ProblemEditor, int>(e => e.ImportAsync(teacher.TeacherId, read));
        var copy = await GetProblemAsync(teacher.TeacherId, imported);
        Assert.Equal((ProblemAccess.Editable, false), (copy.Access, copy.IsPublished));
        Assert.Equal((original.Title, original.TopicId, original.Difficulty, original.TimeLimitMs, original.CompareMode, original.StatementMarkdown),
            (copy.Title, copy.TopicId, copy.Difficulty, copy.TimeLimitMs, copy.CompareMode, copy.StatementMarkdown));
        Assert.Equal(original.Tests, copy.Tests);
        Assert.Equal(original.Languages, copy.Languages);

        var unknownTopic = read with { TopicCode = "ZZ9" };
        Assert.Contains("isn't in this HASA Lab's curriculum", (await Assert.ThrowsAsync<AccountException>(() =>
            Use<ProblemEditor, int>(e => e.ImportAsync(teacher.TeacherId, unknownTopic)))).Message);
    }

    // ── Fill in the blanks (§6.2) ───────────────────────────────────────────────────────

    [Fact]
    public async Task Fill_in_the_blank_answers_are_judged_inside_the_teachers_template()
    {
        hub.RequireHub();
        Assert.SkipUnless(hub.Services.GetRequiredService<RunnerFactory>().Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var ct = TestContext.Current.CancellationToken;
        var (teacher, section) = await hub.CreateTeacherAsync("CT11");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow("T11-1", "Cruz", "Ana", null)]));
        var largest = await hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey == "120-fill-largest-element")).ProblemId);
        var activity = await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, Draft("Blanks", new ActivityProblemDraft(largest, 10, []))));
        var session = await Use<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));

        var ana = await SignedInStudentAsync(section, "T11-1");
        var joined = await ana.JoinSessionAsync(session.SessionPin, ct);
        var problem = Assert.Single(joined.Problems);
        Assert.Equal(ProblemType.FillBlanks, problem.Type);
        var python = problem.Languages.Single(l => l.Language == LanguageId.Python);
        Assert.Contains("largest = {{blank:1}}", python.Template);
        Assert.Contains("first element", Assert.Single(python.Blanks!).Hint);   // hints are sent; the rule itself isn't

        Dictionary<int, string> Answers(string first, string loop, string update) => new() { [1] = first, [2] = loop, [3] = update };
        Task<VerdictReport> Submit(Dictionary<int, string>? blanks, string code = "") =>
            SubmitAndWaitAsync(ana, new SubmitRequest(largest, LanguageId.Python, code, blanks));

        // Starting from 0 breaks blank 1's rule: no test runs.
        var broken = await Submit(Answers("0", "x in nums", "largest = x"));
        Assert.Equal((Verdict.BlankRuleFailed, 0m), (broken.Verdict, broken.Score));
        Assert.Contains("Blank 1", broken.CompileOutput);
        Assert.Contains("Hint:", broken.CompileOutput);

        Assert.Equal(Verdict.WrongAnswer, (await Submit(Answers("nums[0]", "x in nums", "pass"))).Verdict);

        // The program sent along is ignored: the Hub fills the answers into its own template.
        var accepted = await Submit(Answers("nums[0]", "x in nums", "largest = x"), code: "print('anything')\n");
        Assert.Equal((Verdict.Accepted, 10m), (accepted.Verdict, accepted.Score));
        var stored = await hub.WithAccountsAsync(async (_, db) => (await db.Submissions.SingleAsync(s => s.SubmissionId == accepted.SubmissionId)).SourceCode);
        Assert.Equal("largest = x", SourceAssembler.ParseAnswers(stored)![3]);

        async Task<string> Refusal(Dictionary<int, string>? blanks) =>
            (await Assert.ThrowsAsync<HubClientException>(() => ana.SubmitAsync(new SubmitRequest(largest, LanguageId.Python, "x = 1", blanks), ct))).Message;
        Assert.StartsWith("Fill in the blanks", await Refusal(null));
        Assert.StartsWith("Fill in the blanks", await Refusal(Answers(" ", "", "")));
        Assert.StartsWith("Your answers don't match", await Refusal(new() { [9] = "x" }));
    }

    private const string SumTemplate = "a, b = map(int, input().split())\nprint({{blank:1}})\n";

    private async Task<ProblemDraft> NewFillInProblemAsync(string title)
    {
        var sum = await NewSumProblemAsync(title);
        return sum with
        {
            Type = ProblemType.FillBlanks,
            Languages = [new LanguageDraft(LanguageId.Python, "", null, "a, b = map(int, input().split())\nprint(a + b)\n", SumTemplate,
                [new BlankSpec(1, BlankMatchMode.Regex, @"a\s*\+\s*b", "Add the two numbers.")])],
        };
    }

    [Fact]
    public async Task Fill_in_problems_are_authored_with_a_template_and_blank_rules()
    {
        hub.RequireHub();
        Assert.SkipUnless(hub.Services.GetRequiredService<RunnerFactory>().Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var (teacher, _) = await hub.CreateTeacherAsync("CT12");
        var good = await NewFillInProblemAsync("Fill the sum (CT12)");
        async Task<string> Refusal(ProblemDraft d) => (await Assert.ThrowsAsync<AccountException>(() => SaveProblemAsync(teacher.TeacherId, d))).Message;
        LanguageDraft Python(ProblemDraft d) => d.Languages[0];

        Assert.StartsWith("Write the Python fill-in template", await Refusal(good with { Languages = [Python(good) with { Template = "" }] }));
        Assert.Contains("has no blanks", await Refusal(good with { Languages = [Python(good) with { Template = "print(1)\n", Blanks = null }] }));
        Assert.Contains("the template has no {{blank:2}}", await Refusal(good with { Languages = [Python(good) with { Blanks = [new BlankSpec(2, BlankMatchMode.Exact, "x")] }] }));
        Assert.Contains("isn't a valid regular expression", await Refusal(good with { Languages = [Python(good) with { Blanks = [new BlankSpec(1, BlankMatchMode.Regex, "(")] }] }));
        Assert.Contains("write the accepted answer", await Refusal(good with { Languages = [Python(good) with { Blanks = [new BlankSpec(1, BlankMatchMode.Exact, " ")] }] }));
        Assert.Contains("the code outside the blanks differs", await Refusal(good with { Languages = [Python(good) with { Solution = "print(sum(map(int, input().split())))\n" }] }));

        var id = await SaveProblemAsync(teacher.TeacherId, good);
        var saved = await GetProblemAsync(teacher.TeacherId, id);
        Assert.Equal((ProblemType.FillBlanks, SumTemplate), (saved.Type, Python(saved).Template));
        Assert.Equal(new BlankSpec(1, BlankMatchMode.Regex, @"a\s*\+\s*b", "Add the two numbers."), Assert.Single(Python(saved).Blanks!));
        Assert.True((await Use<ProblemEditor, PublishResult>(x => x.PublishAsync(teacher.TeacherId, id))).Published);

        // A hint is wording: still published. A rule is judging: a draft again, and validation checks the reference against it.
        await SaveProblemAsync(teacher.TeacherId, saved with { Languages = [Python(saved) with { Blanks = [new BlankSpec(1, BlankMatchMode.Regex, @"a\s*\+\s*b", "Use +.")] }] });
        Assert.True((await GetProblemAsync(teacher.TeacherId, id)).IsPublished);
        await SaveProblemAsync(teacher.TeacherId, saved with { Languages = [Python(saved) with { Blanks = [new BlankSpec(1, BlankMatchMode.Exact, "b + a")] }] });
        Assert.False((await GetProblemAsync(teacher.TeacherId, id)).IsPublished);
        var refused = await Use<ProblemEditor, PublishResult>(x => x.PublishAsync(teacher.TeacherId, id));
        Assert.False(refused.Published);
        Assert.Contains("rejects the reference answer", Assert.Single(refused.Validation.Languages).Detail);

        // Template and rules travel in .hasa packages.
        var package = await Use<ProblemEditor, ProblemPackage>(e => e.ExportAsync(teacher.TeacherId, id));
        using var file = new MemoryStream();
        HasaArchive.Write(package, file);
        file.Position = 0;
        var copy = await GetProblemAsync(teacher.TeacherId, await Use<ProblemEditor, int>(e => e.ImportAsync(teacher.TeacherId, HasaArchive.Read(file))));
        Assert.Equal((ProblemType.FillBlanks, SumTemplate), (copy.Type, Python(copy).Template));
        Assert.Equal(new BlankSpec(1, BlankMatchMode.Exact, "b + a"), Assert.Single(Python(copy).Blanks!));
    }

    [Fact]
    public async Task The_bundled_fill_in_problems_keep_their_templates_and_rules()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("CT13");
        var id = await hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey == "121-fill-recursive-factorial")).ProblemId);
        var draft = await GetProblemAsync(teacher.TeacherId, id);
        Assert.Equal((ProblemType.FillBlanks, 7), (draft.Type, draft.Languages.Count));
        Assert.All(draft.Languages, l =>
        {
            Assert.Equal([1, 2, 3], SourceAssembler.FindBlanks(l.Template!));
            var answers = SourceAssembler.TryExtractAnswers(l.Template!, l.Solution!);
            Assert.NotNull(answers);
            Assert.Empty(SourceAssembler.CheckBlankRules(l.Blanks!.Select(b => new BlankRule(b.No, b.Match, b.Pattern)), answers));
            Assert.Equal(BlankMatchMode.Regex, Assert.Single(l.Blanks!).Match);
        });
    }

    private static async Task<VerdictReport> SubmitAndWaitAsync(HubClient client, SubmitRequest request)
    {
        var verdict = new TaskCompletionSource<VerdictReport>();
        void OnVerdict(VerdictReport r) => verdict.TrySetResult(r);
        client.VerdictReady += OnVerdict;
        try
        {
            await client.SubmitAsync(request, TestContext.Current.CancellationToken);
            return await verdict.Task.WaitAsync(TimeSpan.FromSeconds(90), TestContext.Current.CancellationToken);
        }
        finally
        {
            client.VerdictReady -= OnVerdict;
        }
    }
}
