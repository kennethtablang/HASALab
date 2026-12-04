using System.Collections.Concurrent;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Judge;
using HasaLab.Protocol;
using HasaLab.Student.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Hub.Tests;

/// <summary>
/// Phase 6 live monitoring (FR-T-10–17, FR-S-14): live code and Run mirroring, violations, the session timer (pause,
/// extend, time up), collecting final code, one student's lock and removal, and the seat map layout.
/// </summary>
public class LiveMonitorTests(HubFixture hub) : IAsyncLifetime
{
    private readonly List<HubClient> _clients = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<T> Use<TService, T>(Func<TService, Task<T>> action) where TService : notnull => hub.WithServiceAsync(action);

    private Task Use<TService>(Func<TService, Task> action) where TService : notnull =>
        hub.WithServiceAsync<TService, bool>(async s => { await action(s); return true; });

    private void RequirePython() =>
        Assert.SkipUnless(hub.Services.GetRequiredService<RunnerFactory>().Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");

    private Task<int> HelloIdAsync() => hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId);

    private Task<string> ReferenceAsync(int problemId) => hub.WithAccountsAsync(async (_, db) =>
        (await db.ProblemLanguages.SingleAsync(l => l.ProblemId == problemId && l.LanguageId == LanguageId.Python)).ReferenceSolution!);

    /// <summary>A teacher, a section with these students on its class list, and a live session of a one-problem activity.</summary>
    private async Task<(Teacher Teacher, Section Section, LabSession Session, int HelloId)> LiveSessionAsync(string tag, int? minutes, params string[] numbers)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [.. numbers.Select((n, i) => new ClassListRow(n, "Student" + i, "Ana", null))]));
        var hello = await HelloIdAsync();
        var activity = await Use<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Live " + tag, minutes, false, false, ShieldTrigger.OnAccepted, [new ActivityProblemDraft(hello, 10, [])])));
        var session = await Use<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        return (teacher, section, session, hello);
    }

    private async Task<(HubClient Client, JoinSessionResult Joined)> JoinedStudentAsync(Section section, LabSession session, string number)
    {
        var client = new HubClient("PC-" + number, "0.6.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        await client.ProbeAsync(hub.Server.BaseAddress, Ct);
        await client.RegisterAsync(new RegisterRequest(number, "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), Ct);
        await client.LoginAsync(number, "secret123", Ct);
        await client.ConnectAsync(Ct);
        return (client, await client.JoinSessionAsync(session.SessionPin, Ct));
    }

    private Task<int> SeatIdAsync(LabSession session, string number) => hub.WithAccountsAsync(async (_, db) =>
        await db.SessionStudents.Where(s => s.LabSessionId == session.LabSessionId && s.Student.StudentNumber == number)
            .Select(s => s.SessionStudentId).SingleAsync());

    /// <summary>Polls until <paramref name="probe"/> returns a value (the Hub handles sent messages in the background).</summary>
    private static async Task<T> UntilAsync<T>(Func<Task<T?>> probe, string what, int seconds = 10) where T : class
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            if (await probe() is { } value) return value;
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Timed out waiting for " + what);
            await Task.Delay(100, Ct);
        }
    }

    private static Task<T> NextAsync<T>(Action<Action<T>> subscribe)
    {
        var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        subscribe(value => tcs.TrySetResult(value));
        return tcs.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
    }

    // ── Live code, Run mirror, snapshots and violations (FR-T-12, FR-T-15) ─────────────────────

    [Fact]
    public async Task The_teacher_sees_live_code_runs_and_violations()
    {
        hub.RequireHub();
        var (teacher, section, session, hello) = await LiveSessionAsync("LM1", 45, "L1-1");
        var (ana, _) = await JoinedStudentAsync(section, session, "L1-1");
        var seat = await SeatIdAsync(session, "L1-1");
        var updated = NextAsync<int>(h => hub.Services.GetRequiredService<LabEvents>().CodeUpdated += (s, id) => { if (id == seat) h(id); });

        Task<LiveCodeView> LiveAsync() => Use<MonitorService, LiveCodeView>(async m =>
            (await m.LiveCodeAsync(teacher.TeacherId, session.LabSessionId, [seat])).Single());

        await ana.SendCodeAsync(new CodeUpdate(hello, LanguageId.Python, "print('hi')\n"));
        await updated;
        var live = await UntilAsync(async () => (await LiveAsync()).Code, "live code");
        Assert.Equal((hello, LanguageId.Python, "print('hi')\n"), (live.ProblemId, live.Language, live.Code));
        Assert.Equal(1, await hub.WithAccountsAsync((_, db) => db.CodeSnapshots.CountAsync(c => c.SessionStudentId == seat)));

        // Code for a problem outside the activity is ignored; a second change within 30 s isn't another snapshot.
        await ana.SendCodeAsync(new CodeUpdate(999_999, LanguageId.Python, "print('elsewhere')"));
        await ana.SendCodeAsync(new CodeUpdate(hello, LanguageId.Python, "print('hello')\n"));
        await UntilAsync(async () => (await LiveAsync()).Code is { Code: "print('hello')\n" } c ? c : null, "the second change");
        Assert.Equal(1, await hub.WithAccountsAsync((_, db) => db.CodeSnapshots.CountAsync(c => c.SessionStudentId == seat)));

        await ana.SendRunAsync(new RunMirror(hello, LanguageId.Python, "1/2 samples passed", 1, 2, "Hello, Juan!"));
        var run = await UntilAsync(async () => (await LiveAsync()).Run, "the mirrored run");
        Assert.Equal(("1/2 samples passed", 1, 2, "Hello, Juan!"), (run.Summary, run.Passed, run.Total, run.Output));

        // Violations: stored, counted on the tile, and repeats within a few seconds dropped.
        await ana.ReportViolationAsync(ViolationType.ExternalPaste, "Pasted 120 characters");
        await ana.ReportViolationAsync(ViolationType.ExternalPaste, "Pasted 121 characters");
        var violations = await UntilAsync(async () =>
        {
            var rows = await Use<MonitorService, IReadOnlyList<ViolationRow>>(m => m.ViolationsAsync(teacher.TeacherId, session.LabSessionId));
            return rows.Count > 0 ? rows : null;
        }, "the violation");
        await Task.Delay(300, Ct);
        Assert.Equal(1, await hub.WithAccountsAsync((_, db) => db.Violations.CountAsync(v => v.SessionStudentId == seat)));
        Assert.Equal((ViolationType.ExternalPaste, "Pasted 120 characters"), (violations[0].Type, violations[0].Details));

        var tile = (await Use<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId))).Seats.Single();
        Assert.Equal((1, LanguageId.Python, "Run 1/2"), (tile.Violations, tile.Language, tile.LastRun));

        // Another teacher can't read it.
        var (other, _) = await hub.CreateTeacherAsync("LM1b");
        await Assert.ThrowsAnyAsync<Exception>(() => Use<MonitorService, IReadOnlyList<LiveCodeView>>(m => m.LiveCodeAsync(other.TeacherId, session.LabSessionId, [seat])));
    }

    // ── Timer: pause, resume, extend (FR-T-16) ───────────────────────────────────────────────

    [Fact]
    public async Task Pausing_stops_the_clock_and_submissions_and_extending_adds_time()
    {
        hub.RequireHub();
        var (teacher, section, session, hello) = await LiveSessionAsync("LM2", 45, "L2-1");
        var (ana, joined) = await JoinedStudentAsync(section, session, "L2-1");
        Assert.InRange(joined.Session.Timer!.RemainingSeconds!.Value, 44 * 60, 45 * 60);
        Assert.False(joined.Session.Timer.Paused);

        var pausedPush = NextAsync<SessionTimer>(h => ana.TimerUpdated += h);
        var paused = await Use<SessionService, SessionTimer>(s => s.PauseAsync(teacher.TeacherId, session.LabSessionId));
        Assert.True(paused.Paused);
        Assert.Equal(paused, await pausedPush);
        var refused = await Assert.ThrowsAsync<HubClientException>(() => ana.SubmitAsync(new SubmitRequest(hello, LanguageId.Python, "print(1)"), Ct));
        Assert.Contains("paused", refused.Message);

        // Paused time doesn't count: pretend the pause lasted 20 minutes.
        await hub.WithAccountsAsync(async (_, db) => await db.LabSessions.Where(s => s.LabSessionId == session.LabSessionId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.PausedAt, s => s.PausedAt!.Value.AddMinutes(-20))));
        var resumed = await Use<SessionService, SessionTimer>(s => s.ResumeAsync(teacher.TeacherId, session.LabSessionId));
        Assert.False(resumed.Paused);
        Assert.InRange(resumed.RemainingSeconds!.Value, 44 * 60, 45 * 60);

        var extended = await Use<SessionService, SessionTimer>(s => s.ExtendAsync(teacher.TeacherId, session.LabSessionId, 10));
        Assert.InRange(extended.RemainingSeconds!.Value, 54 * 60, 55 * 60);
        var summary = await Use<GradebookService, SessionSummary>(g => g.GetSessionAsync(teacher.TeacherId, session.LabSessionId));
        Assert.Equal(10, summary.ExtraMinutes);
        Assert.True(summary.PausedSeconds >= 20 * 60);

        await Assert.ThrowsAsync<AccountException>(() => Use<SessionService, SessionTimer>(s => s.ResumeAsync(teacher.TeacherId, session.LabSessionId)));
        await Assert.ThrowsAsync<AccountException>(() => Use<SessionService, SessionTimer>(s => s.ExtendAsync(teacher.TeacherId, session.LabSessionId, 0)));

        var (_, untimedSection, untimed, _) = await LiveSessionAsync("LM2b", null, "L2-9");
        var untimedTeacher = await hub.WithAccountsAsync((_, db) => db.Sections.Where(s => s.SectionId == untimedSection.SectionId).Select(s => s.TeacherId).SingleAsync());
        var noLimit = await Assert.ThrowsAsync<AccountException>(() => Use<SessionService, SessionTimer>(s => s.ExtendAsync(untimedTeacher, untimed.LabSessionId, 5)));
        Assert.Contains("no time limit", noLimit.Message);
    }

    // ── Time up and final code (FR-S-14, FR-T-14) ───────────────────────────────────────────

    [Fact]
    public async Task At_time_up_the_last_code_is_collected_and_judged_once()
    {
        hub.RequireHub();
        RequirePython();
        var (teacher, section, session, hello) = await LiveSessionAsync("LM3", 30, "L3-1");
        var (ana, _) = await JoinedStudentAsync(section, session, "L3-1");
        var code = await ReferenceAsync(hello);
        var reasons = new ConcurrentQueue<string>();
        ana.ForceSubmitRequested += reasons.Enqueue;
        ana.CollectFinalCode = () => [new SubmitRequest(hello, LanguageId.Python, code)];

        // 31 minutes in: the Hub's clock notices, marks the time and asks every PC for its code.
        await hub.WithAccountsAsync(async (_, db) => await db.LabSessions.Where(s => s.LabSessionId == session.LabSessionId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.StartedAt, DateTime.UtcNow.AddMinutes(-31))));
        var finalSent = NextAsync<(IReadOnlyList<SubmitReceipt>, string?)>(h => ana.FinalSubmitted += (r, e) => h((r, e)));
        var verdict = NextAsync<VerdictReport>(h => ana.VerdictReady += h);
        await hub.Services.GetRequiredService<SessionClockService>().CheckAsync(Ct);

        var (receipts, error) = await finalSent;
        Assert.Null(error);
        Assert.Equal(hello, Assert.Single(receipts).ProblemId);
        Assert.Equal(SessionService.TimeUpReason, Assert.Single(reasons));
        Assert.Equal(Verdict.Accepted, (await verdict).Verdict);
        Assert.NotNull(await hub.WithAccountsAsync((_, db) => db.LabSessions.Where(s => s.LabSessionId == session.LabSessionId).Select(s => s.TimeUpAt).SingleAsync()));

        // Normal submissions are closed; asking again doesn't judge the same code twice.
        var closed = await Assert.ThrowsAsync<HubClientException>(() => ana.SubmitAsync(new SubmitRequest(hello, LanguageId.Python, code), Ct));
        Assert.StartsWith("Time is up", closed.Message);
        var again = NextAsync<(IReadOnlyList<SubmitReceipt>, string?)>(h => ana.FinalSubmitted += (r, e) => h((r, e)));
        await Use<SessionService>(s => s.ForceSubmitAsync(teacher.TeacherId, session.LabSessionId));
        var (none, noError) = await again;
        Assert.Empty(none);
        Assert.Null(noError);
        Assert.Equal(1, await hub.WithAccountsAsync((_, db) => db.Submissions.CountAsync(s => s.SessionStudent.LabSessionId == session.LabSessionId)));

        // After the grace period final code is refused too.
        await hub.WithAccountsAsync(async (_, db) => await db.LabSessions.Where(s => s.LabSessionId == session.LabSessionId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.TimeUpAt, DateTime.UtcNow.AddMinutes(-3))));
        ana.CollectFinalCode = () => [new SubmitRequest(hello, LanguageId.Python, code + "# changed\n")];
        var late = NextAsync<(IReadOnlyList<SubmitReceipt>, string?)>(h => ana.FinalSubmitted += (r, e) => h((r, e)));
        await Use<SessionService>(s => s.ForceSubmitAsync(teacher.TeacherId, session.LabSessionId));
        Assert.Contains("closed", (await late).Item2);

        // Extending reopens submissions.
        await Use<SessionService, SessionTimer>(s => s.ExtendAsync(teacher.TeacherId, session.LabSessionId, 10));
        var receipt = await ana.SubmitAsync(new SubmitRequest(hello, LanguageId.Python, code + "# again\n"), Ct);
        Assert.Equal(hello, receipt.ProblemId);
    }

    // ── One student: lock, message, remove, re-admit; ending collects code (FR-T-14, FR-T-17) ────

    [Fact]
    public async Task One_student_can_be_locked_removed_and_readmitted_and_ending_collects_code_first()
    {
        hub.RequireHub();
        var (teacher, section, session, hello) = await LiveSessionAsync("LM4", 45, "L4-1", "L4-2");
        var (ana, _) = await JoinedStudentAsync(section, session, "L4-1");
        var (ben, _) = await JoinedStudentAsync(section, session, "L4-2");
        var anaSeat = await SeatIdAsync(session, "L4-1");
        var benSeat = await SeatIdAsync(session, "L4-2");
        var anaEvents = new ConcurrentQueue<string>();
        var benEvents = new ConcurrentQueue<string>();
        ana.LockScreen += m => anaEvents.Enqueue("lock:" + m);
        ana.Broadcast += (m, _) => anaEvents.Enqueue("message:" + m);
        ben.LockScreen += m => benEvents.Enqueue("lock:" + m);
        ben.Broadcast += (m, _) => benEvents.Enqueue("message:" + m);

        await Use<SessionService>(s => s.LockScreensAsync(teacher.TeacherId, session.LabSessionId, "Eyes on me, Ana", anaSeat));
        await Use<SessionService>(s => s.BroadcastAsync(teacher.TeacherId, session.LabSessionId, "Check line 3", BroadcastSeverity.Info, anaSeat));
        await UntilAsync(() => Task.FromResult(anaEvents.Count >= 2 ? anaEvents : null), "Ana's lock and message");
        Assert.Equal(["lock:Eyes on me, Ana", "message:Check line 3"], anaEvents);
        await Task.Delay(300, Ct);
        Assert.Empty(benEvents);

        // A reconnecting PC stays locked; the teacher's tile shows it.
        Assert.Equal("Eyes on me, Ana", (await ana.JoinSessionAsync(session.SessionPin, Ct)).Lock?.Message);
        var snapshot = await Use<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId));
        Assert.True(snapshot.Seats.Single(s => s.SessionStudentId == anaSeat).IsLocked);
        Assert.False(snapshot.Seats.Single(s => s.SessionStudentId == benSeat).IsLocked);
        await Use<SessionService>(s => s.UnlockScreensAsync(teacher.TeacherId, session.LabSessionId, anaSeat));
        Assert.Null((await ana.JoinSessionAsync(session.SessionPin, Ct)).Lock);

        // Lock everyone, then rejoin: locked. Unlock everyone: not.
        await Use<SessionService>(s => s.LockScreensAsync(teacher.TeacherId, session.LabSessionId, null));
        Assert.NotNull((await ben.JoinSessionAsync(session.SessionPin, Ct)).Lock);
        await Use<SessionService>(s => s.UnlockScreensAsync(teacher.TeacherId, session.LabSessionId));
        Assert.Null((await ben.JoinSessionAsync(session.SessionPin, Ct)).Lock);

        // Remove Ben: he's sent home and can't rejoin until re-admitted.
        var benEnded = NextAsync<string>(h => ben.SessionEnded += h);
        await Use<SessionService>(s => s.RemoveStudentAsync(teacher.TeacherId, session.LabSessionId, benSeat));
        Assert.Contains("removed you", await benEnded);
        var refused = await Assert.ThrowsAsync<HubClientException>(() => ben.JoinSessionAsync(session.SessionPin, Ct));
        Assert.Contains("removed you", refused.Message);
        Assert.True((await Use<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId)))
            .Seats.Single(s => s.SessionStudentId == benSeat).IsRemoved);
        await Use<SessionService>(s => s.ReadmitStudentAsync(teacher.TeacherId, session.LabSessionId, benSeat));
        await ben.JoinSessionAsync(session.SessionPin, Ct);

        // Messages and collecting code need the student online.
        await ben.DisposeAsync();
        _clients.Remove(ben);
        var offline = await UntilAsync(async () =>
        {
            try
            {
                await Use<SessionService>(s => s.ForceSubmitAsync(teacher.TeacherId, session.LabSessionId, benSeat));
                return null;
            }
            catch (AccountException e)
            {
                return e;
            }
        }, "Ben to be offline");
        Assert.Contains("isn't connected", offline.Message);

        // Ending: Ana is asked for her code before the session ends on her PC.
        var order = new ConcurrentQueue<string>();
        ana.CollectFinalCode = () => { order.Enqueue("collect"); return []; };
        var ended = NextAsync<string>(h => ana.SessionEnded += s => { order.Enqueue("ended"); h(s); });
        await Use<SessionService>(s => s.EndAsync(teacher.TeacherId, session.LabSessionId, "Done."));
        await ended;
        Assert.Equal(["collect", "ended"], order);
    }

    // ── Seat map layout (FR-T-10) ────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_seat_map_layout_is_saved_for_the_lab_and_cleaned_up()
    {
        hub.RequireHub();
        var (teacher, _) = await hub.CreateTeacherAsync("LM5");
        var saved = await Use<MonitorService, SeatLayout>(m => m.SaveSeatLayoutAsync(teacher.TeacherId, new SeatLayout(4, 6, new Dictionary<string, SeatPosition>
        {
            ["CL2-PC01"] = new(1, 1),
            ["cl2-pc01"] = new(1, 2),      // the same PC again (names ignore case): dropped
            ["CL2-PC02"] = new(1, 1),      // a taken cell: dropped
            ["CL2-PC03"] = new(5, 1),      // outside the grid: dropped
            ["CL2-PC04"] = new(4, 6),
        })));
        Assert.Equal((4, 6), (saved.Rows, saved.Columns));
        Assert.Equal(["CL2-PC01", "CL2-PC04"], saved.Seats.Keys.Order());

        var loaded = await Use<MonitorService, SeatLayout>(m => m.GetSeatLayoutAsync());
        Assert.Equal(new SeatPosition(4, 6), loaded.Seats["cl2-pc04"]);
        await Assert.ThrowsAsync<AccountException>(() => Use<MonitorService, SeatLayout>(m =>
            m.SaveSeatLayoutAsync(teacher.TeacherId, new SeatLayout(0, 30, new Dictionary<string, SeatPosition>()))));
    }

    [Fact]
    public void Session_time_counts_extensions_and_leaves_out_pauses()
    {
        var start = new DateTime(2026, 12, 4, 8, 0, 0, DateTimeKind.Utc);
        var now = start.AddMinutes(30);
        Assert.Null(SessionTime.Remaining(start, null, 0, 0, null, now));
        Assert.Equal(TimeSpan.FromMinutes(15), SessionTime.Remaining(start, 45, 0, 0, null, now));
        Assert.Equal(TimeSpan.FromMinutes(25), SessionTime.Remaining(start, 45, 10, 0, null, now));
        Assert.Equal(TimeSpan.FromMinutes(20), SessionTime.Remaining(start, 45, 0, 300, null, now));
        Assert.Equal(TimeSpan.FromMinutes(25), SessionTime.Remaining(start, 45, 0, 0, start.AddMinutes(20), now));   // paused at 20 min
        Assert.Equal(TimeSpan.Zero, SessionTime.Remaining(start, 20, 0, 0, null, now));
        Assert.Equal(new SessionTimer(900, false), SessionTime.Timer(start, 45, 0, 0, null, LabSessionStatus.Live, now));
    }
}
