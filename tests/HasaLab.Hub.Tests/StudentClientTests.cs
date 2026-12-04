using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using HasaLab.Student.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Tests;

/// <summary>
/// HASA Student's <see cref="HubClient"/> against the real Hub: what the sign-in, register and join screens do
/// (FR-S-01/04/16/17/21, §3.3).
/// </summary>
public class StudentClientTests(HubFixture hub) : IAsyncLifetime
{
    private readonly List<HubClient> _clients = [];
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    private async Task<HubClient> ClientAsync(string machine)
    {
        var client = new HubClient(machine, "0.4.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        Assert.NotNull(await client.ProbeAsync(hub.Server.BaseAddress, TestContext.Current.CancellationToken));
        return client;
    }

    /// <summary>A teacher, a section with one class-list student, and a live session on the casting problem.</summary>
    private async Task<(int TeacherId, Section Section, LabSession Session)> LabAsync(string tag)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow(tag + "-1", "Cruz", "Ana", null)]));
        var activityId = await hub.WithAccountsAsync(async (_, db) =>
        {
            var problem = await db.Problems.SingleAsync(p => p.ExternalKey == "213-media-library-casting");
            var activity = new Activity { TeacherId = teacher.TeacherId, Title = "Lab " + tag, DurationMinutes = 45, CreatedAt = DateTime.UtcNow };
            activity.Problems.Add(new ActivityProblem { ProblemId = problem.ProblemId, Points = 10, SortOrder = 1, AllowedLanguagesMask = ActivityProblem.MaskOf(LanguageId.Java) });
            db.Activities.Add(activity);
            await db.SaveChangesAsync();
            return activity.ActivityId;
        });
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activityId, section.SectionId));
        return (teacher.TeacherId, section, session);
    }

    [Theory]
    [InlineData("192.168.1.10", "http://192.168.1.10:5080/")]
    [InlineData("teacher-pc", "http://teacher-pc:5080/")]
    [InlineData(" 10.0.0.5:6000 ", "http://10.0.0.5:6000/")]
    [InlineData("http://teacher-pc", "http://teacher-pc:5080/")]
    [InlineData("http://teacher-pc:80/hubs/lab", "http://teacher-pc/")]
    [InlineData("auto", null)]
    [InlineData("", null)]
    [InlineData("ftp://x", null)]
    public void Addresses_typed_by_students_are_understood(string text, string? expected) =>
        Assert.Equal(expected, HubClient.ParseAddress(text)?.ToString());

    [Fact]
    public void Hub_errors_show_only_the_hubs_own_message() =>
        Assert.Equal("No live session has that PIN.", HubClient.CleanHubMessage(
            "An unexpected error occurred invoking 'JoinSession' on the server. HubException: No live session has that PIN."));

    [Fact]
    public async Task Register_sign_in_connect_and_join_like_the_student_app()
    {
        hub.RequireHub();
        var ct = TestContext.Current.CancellationToken;
        var (_, section, session) = await LabAsync("C1");
        var client = await ClientAsync("CL2-PC07");
        Assert.Equal("Test Lab", client.Info!.LabName);

        var registered = await client.RegisterAsync(new RegisterRequest("C1-1", "Cruz", "Ana", null, null, "ana-c1", "secret123", section.EnrollmentCode), ct);
        Assert.Equal(AccountStatus.Active, registered.Status);

        var states = new List<HubLinkState>();
        client.StateChanged += s => { lock (states) states.Add(s); };
        var login = await client.LoginAsync("ana-c1", "secret123", ct);
        Assert.Null(login.ActiveOnMachine);
        Assert.False(login.MustChangePassword);
        await client.ConnectAsync(ct);
        Assert.Equal(HubLinkState.Connected, client.State);
        Assert.Equal([HubLinkState.Connecting, HubLinkState.Connected], states);

        var wrong = await Assert.ThrowsAsync<HubClientException>(() => client.JoinSessionAsync("123", ct));
        Assert.StartsWith("No live session has that PIN", wrong.Message);

        var joined = await client.JoinSessionAsync(session.SessionPin[..3] + " " + session.SessionPin[3..], ct);   // spaces are ignored
        Assert.Equal("Lab C1", joined.Session.ActivityTitle);
        var problem = Assert.Single(joined.Problems);
        Assert.Equal([LanguageId.Java], problem.Languages.Select(l => l.Language));

        // The activity becomes the workspace's problem list, numbered in activity order.
        var model = Student.Models.SessionProblems.FromSession(problem, 1);
        Assert.Equal(("1", problem.ProblemId, 1), (model.Code, model.Id, model.SortOrder));
        Assert.True(model.UsesHarness);
        Assert.Equal(problem.Samples.Count, model.SampleTests.Count);

        // Heartbeat every 5 s (§15.1): the teacher sees the seat as active, and on which machine.
        client.ActiveProblem = () => problem.ProblemId;
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(12);
        SessionStudent seat;
        do
        {
            await Task.Delay(500, ct);
            seat = await hub.WithAccountsAsync((_, db) => db.SessionStudents.AsNoTracking().SingleAsync(s => s.LabSessionId == session.LabSessionId));
        } while (seat.LastHeartbeatAt is null || seat.LastHeartbeatAt <= seat.JoinedAt && DateTime.UtcNow < deadline);
        Assert.True(seat.LastHeartbeatAt > seat.JoinedAt);
        Assert.Equal("CL2-PC07", seat.MachineName);
    }

    [Fact]
    public async Task Teacher_messages_and_the_end_of_the_session_reach_the_app()
    {
        hub.RequireHub();
        var ct = TestContext.Current.CancellationToken;
        var (teacherId, section, session) = await LabAsync("C2");
        var client = await ClientAsync("CL2-PC08");
        await client.RegisterAsync(new RegisterRequest("C2-1", "Cruz", "Ana", null, null, "ana-c2", "secret123", section.EnrollmentCode), ct);
        await client.LoginAsync("C2-1", "secret123", ct);
        await client.ConnectAsync(ct);
        await client.JoinSessionAsync(session.SessionPin, ct);

        var locked = new TaskCompletionSource<string?>();
        var unlocked = new TaskCompletionSource();
        var broadcast = new TaskCompletionSource<(string, BroadcastSeverity)>();
        var ended = new TaskCompletionSource<string>();
        client.LockScreen += m => locked.TrySetResult(m);
        client.UnlockScreen += () => unlocked.TrySetResult();
        client.Broadcast += (m, s) => broadcast.TrySetResult((m, s));
        client.SessionEnded += s => ended.TrySetResult(s);

        await hub.WithServiceAsync<SessionService, int>(async s =>
        {
            await s.LockScreensAsync(teacherId, session.LabSessionId, null);
            await s.UnlockScreensAsync(teacherId, session.LabSessionId);
            await s.BroadcastAsync(teacherId, session.LabSessionId, "Save your work", BroadcastSeverity.Urgent);
            await s.EndAsync(teacherId, session.LabSessionId, "Thanks, everyone");
            return 0;
        });

        Assert.Null(await locked.Task.WaitAsync(Wait, ct));
        await unlocked.Task.WaitAsync(Wait, ct);
        Assert.Equal(("Save your work", BroadcastSeverity.Urgent), await broadcast.Task.WaitAsync(Wait, ct));
        Assert.Equal("Thanks, everyone", await ended.Task.WaitAsync(Wait, ct));
        Assert.Null(client.Session);
        Assert.True(client.IsSignedIn);   // back to Home mode, still signed in
    }

    [Fact]
    public async Task Signing_in_on_a_second_pc_asks_first_then_signs_the_first_out()
    {
        hub.RequireHub();
        var ct = TestContext.Current.CancellationToken;
        var (_, section, _) = await LabAsync("C3");
        var first = await ClientAsync("CL2-PC01");
        await first.RegisterAsync(new RegisterRequest("C3-1", "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), ct);
        await first.LoginAsync("C3-1", "secret123", ct);
        await first.ConnectAsync(ct);
        var kicked = new TaskCompletionSource<string>();
        first.SignedOutElsewhere += m => kicked.TrySetResult(m);

        var second = await ClientAsync("CL2-PC22");
        var login = await second.LoginAsync("C3-1", "secret123", ct);
        Assert.Equal("CL2-PC01", login.ActiveOnMachine);   // the app asks "Continue here?" before connecting

        await second.ConnectAsync(ct);
        Assert.Equal("CL2-PC22", await kicked.Task.WaitAsync(Wait, ct));
        Assert.False(first.IsSignedIn);
        Assert.Equal(HubLinkState.Connected, second.State);
    }

    [Fact]
    public async Task A_reset_password_is_changed_before_connecting()
    {
        hub.RequireHub();
        var ct = TestContext.Current.CancellationToken;
        var (teacherId, section, _) = await LabAsync("C4");
        var client = await ClientAsync("CL2-PC03");
        await client.RegisterAsync(new RegisterRequest("C4-1", "Cruz", "Ana", null, null, "ana-c4", "secret123", section.EnrollmentCode), ct);
        var temporary = await hub.WithAccountsAsync(async (a, db) =>
            await a.ResetPasswordAsync(teacherId, (await db.Users.SingleAsync(u => u.Username == "ana-c4", ct)).UserId, ct));

        var first = await client.LoginAsync("ana-c4", temporary, ct);
        Assert.True(first.MustChangePassword);

        var weak = await Assert.ThrowsAsync<HubClientException>(() => client.ChangePasswordAsync(temporary, "password", ct));
        Assert.Equal(ErrorCodes.WeakPassword, weak.Code);

        var after = await client.ChangePasswordAsync(temporary, "fresh2026pw", ct);
        Assert.False(after.MustChangePassword);
        await client.ConnectAsync(ct);
        Assert.Equal(HubLinkState.Connected, client.State);
    }

    [Fact]
    public async Task Refusals_carry_the_hubs_message()
    {
        hub.RequireHub();
        var ct = TestContext.Current.CancellationToken;
        var client = await ClientAsync("CL2-PC04");
        var e = await Assert.ThrowsAsync<HubClientException>(() => client.LoginAsync("nobody-c5", "secret123", ct));
        Assert.Equal((ErrorCodes.InvalidCredentials, "Wrong username or password."), (e.Code, e.Message));
        Assert.False(client.IsSignedIn);

        var closed = await Assert.ThrowsAsync<HubClientException>(() =>
            client.RegisterAsync(new RegisterRequest("C5-1", "Cruz", "Ana", null, null, null, "secret123", "ZZZZZZZZ"), ct));
        Assert.Equal(ErrorCodes.EnrollmentClosed, closed.Code);
    }

    [Fact]
    public async Task Nothing_answering_means_not_found()
    {
        await using var client = new HubClient("PC", "0.4.0");
        Assert.Null(await client.ProbeAsync(new Uri("http://127.0.0.1:9/"), TestContext.Current.CancellationToken));
        var e = await Assert.ThrowsAsync<HubClientException>(() => client.LoginAsync("a", "b", TestContext.Current.CancellationToken));
        Assert.Equal(HubClientException.Unreachable, e.Code);
    }
}
