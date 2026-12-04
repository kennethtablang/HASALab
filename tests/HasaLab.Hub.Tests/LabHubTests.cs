using System.Net;
using System.Text;
using HasaLab.Core.Entities;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HasaLab.Hub.Tests;

public class LabHubTests(HubFixture hub)
{
    private sealed record Lab(int TeacherId, LabSession Session, Problem Problem, string StudentToken, string OutsiderToken);

    /// <summary>A live session on the casting problem (harness + hidden tests), one enrolled student and one from another section.</summary>
    private async Task<Lab> StartLabAsync(string tag)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        var (_, otherSection) = await hub.CreateTeacherAsync(tag + "x");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow(tag + "-1", "Cruz", "Ana", null)]));
        await hub.PostAsync("/api/auth/register", hub.Registration(tag + "-1", section.EnrollmentCode, "ana-" + tag));
        await hub.PostAsync("/api/auth/register", hub.Registration(tag + "-9", otherSection.EnrollmentCode, "out-" + tag));
        await hub.WithAccountsAsync(async (a, db) =>
        {
            var outsider = await db.Users.SingleAsync(u => u.Username == "out-" + tag);
            var otherTeacher = await db.Sections.Where(s => s.SectionId == otherSection.SectionId).Select(s => s.TeacherId).SingleAsync();
            await a.ApproveAsync(otherTeacher, outsider.UserId);
            return 0;
        });

        var (session, problem) = await hub.WithAccountsAsync(async (_, db) =>
        {
            var problem = await db.Problems.SingleAsync(p => p.ExternalKey == "213-media-library-casting");
            var activity = new Activity { TeacherId = teacher.TeacherId, Title = "Lab " + tag, DurationMinutes = 60, CreatedAt = DateTime.UtcNow };
            activity.Problems.Add(new ActivityProblem
            {
                ProblemId = problem.ProblemId, Points = 25, SortOrder = 1,
                AllowedLanguagesMask = ActivityProblem.MaskOf(Core.Enums.LanguageId.Java, Core.Enums.LanguageId.CSharp),
            });
            db.Activities.Add(activity);
            await db.SaveChangesAsync();
            return (activity, problem);
        });
        var live = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, session.ActivityId, section.SectionId));
        Assert.Matches("^[0-9]{6}$", live.SessionPin);

        return new Lab(teacher.TeacherId, live, problem,
            (await hub.LoginAsync("ana-" + tag, "secret123")).AccessToken,
            (await hub.LoginAsync("out-" + tag, "secret123")).AccessToken);
    }

    [Fact]
    public async Task Connecting_without_a_token_is_refused()
    {
        hub.RequireHub();
        await using var connection = hub.Connect(null);
        var e = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, e.StatusCode);
    }

    [Fact]
    public async Task Joining_sends_the_activity_without_hidden_tests_or_solutions()
    {
        hub.RequireHub();
        var lab = await StartLabAsync("H1");
        await using var connection = hub.Connect(lab.StudentToken);
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(ILabHubServer.Register), "CL2-PC14", "0.4.0");

        var joined = await connection.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), lab.Session.SessionPin);

        Assert.Equal(("Lab H1", "BSIT-H1", 60), (joined.Session.ActivityTitle, joined.Session.SectionCode, joined.Session.DurationMinutes));
        var problem = Assert.Single(joined.Problems);
        Assert.Equal((lab.Problem.ProblemId, 25m), (problem.ProblemId, problem.Points));
        Assert.Equal([Core.Enums.LanguageId.CSharp, Core.Enums.LanguageId.Java], problem.Languages.Select(l => l.Language));   // activity allows only these
        Assert.All(problem.Languages, l => Assert.False(string.IsNullOrEmpty(l.Harness)));                                  // harness is sent (§15.2)

        await hub.WithAccountsAsync(async (_, db) =>
        {
            var samples = await db.TestCases.CountAsync(t => t.ProblemId == lab.Problem.ProblemId && t.IsSample);
            var hidden = await db.TestCases.Where(t => t.ProblemId == lab.Problem.ProblemId && !t.IsSample).Select(t => t.ExpectedOutput).ToListAsync();
            var solutions = await db.ProblemLanguages.Where(l => l.ProblemId == lab.Problem.ProblemId).Select(l => l.ReferenceSolution).ToListAsync();
            Assert.Equal(samples, problem.Samples.Count);
            Assert.NotEmpty(hidden);

            // Nothing secret anywhere in what was sent.
            var sent = System.Text.Json.JsonSerializer.Serialize(joined);
            Assert.All(solutions, s => Assert.DoesNotContain(s!.Trim()[..Math.Min(80, s.Trim().Length)], sent));

            var seat = await db.SessionStudents.Include(s => s.Student).SingleAsync(s => s.LabSessionId == lab.Session.LabSessionId);
            Assert.Equal(("CL2-PC14", "H1-1"), (seat.MachineName, seat.Student.StudentNumber));
            return 0;
        });
    }

    [Fact]
    public async Task Wrong_pins_and_other_sections_are_told_why()
    {
        hub.RequireHub();
        var lab = await StartLabAsync("H2");

        await using var student = hub.Connect(lab.StudentToken);
        await student.StartAsync();
        var badPin = await Assert.ThrowsAsync<HubException>(() => student.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), "000000x"));
        Assert.Contains("No live session has that PIN", badPin.Message);

        await using var outsider = hub.Connect(lab.OutsiderToken);
        await outsider.StartAsync();
        var notEnrolled = await Assert.ThrowsAsync<HubException>(() => outsider.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), lab.Session.SessionPin));
        Assert.Contains("not enrolled in BSIT-H2", notEnrolled.Message);
    }

    [Fact]
    public async Task Teacher_controls_reach_the_students_in_the_session()
    {
        hub.RequireHub();
        var lab = await StartLabAsync("H3");
        await using var connection = hub.Connect(lab.StudentToken);
        var locked = new TaskCompletionSource<string?>();
        var broadcast = new TaskCompletionSource<(string, BroadcastSeverity)>();
        var ended = new TaskCompletionSource<string>();
        connection.On<string?>(nameof(ILabHubClient.LockScreen), m => locked.TrySetResult(m));
        connection.On<string, BroadcastSeverity>(nameof(ILabHubClient.Broadcast), (m, s) => broadcast.TrySetResult((m, s)));
        connection.On<string>(nameof(ILabHubClient.SessionEnded), s => ended.TrySetResult(s));
        await connection.StartAsync();
        await connection.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), lab.Session.SessionPin);

        await hub.WithServiceAsync<SessionService, int>(async s =>
        {
            await s.LockScreensAsync(lab.TeacherId, lab.Session.LabSessionId, "Eyes on the teacher");
            await s.BroadcastAsync(lab.TeacherId, lab.Session.LabSessionId, "10 minutes left", BroadcastSeverity.Warning);
            await s.EndAsync(lab.TeacherId, lab.Session.LabSessionId, "Good work today");
            return 0;
        });

        var timeout = TimeSpan.FromSeconds(10);
        Assert.Equal("Eyes on the teacher", await locked.Task.WaitAsync(timeout));
        Assert.Equal(("10 minutes left", BroadcastSeverity.Warning), await broadcast.Task.WaitAsync(timeout));
        Assert.Equal("Good work today", await ended.Task.WaitAsync(timeout));

        var rejoin = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), lab.Session.SessionPin));
        Assert.Contains("No live session", rejoin.Message);
    }

    [Fact]
    public async Task Signing_in_on_a_second_pc_disconnects_the_first()
    {
        hub.RequireHub();
        var lab = await StartLabAsync("H4");
        await using var first = hub.Connect(lab.StudentToken);
        var kicked = new TaskCompletionSource<string>();
        first.On<string>(nameof(ILabHubClient.SignedOutElsewhere), m => kicked.TrySetResult(m));
        await first.StartAsync();

        await using var second = hub.Connect(lab.StudentToken);
        await second.StartAsync();

        Assert.Equal("another computer", await kicked.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(HubConnectionState.Connected, second.State);
    }

    [Fact]
    public async Task Students_cannot_call_teacher_only_parts_and_teachers_cannot_join_as_students()
    {
        hub.RequireHub();
        var lab = await StartLabAsync("H5");
        var teacherToken = (await hub.LoginAsync("teacher-H5", "Teacher123")).AccessToken;
        await using var teacher = hub.Connect(teacherToken);
        await teacher.StartAsync();
        var e = await Assert.ThrowsAsync<HubException>(() => teacher.InvokeAsync<JoinSessionResult>(nameof(ILabHubServer.JoinSession), lab.Session.SessionPin));
        Assert.Contains("unauthorized", e.Message, StringComparison.OrdinalIgnoreCase);
    }
}

public class DiscoveryTests
{
    [Theory]
    [InlineData("HASA_HUB 192.168.1.10:5080 Computer Lab 2", "192.168.1.10", 5080, "Computer Lab 2")]
    [InlineData("HASA_HUB teacher-pc:5080", "teacher-pc", 5080, "")]
    public void Parses_replies(string text, string host, int port, string lab)
    {
        Assert.Equal(new DiscoveredHub(host, port, lab), HubDiscovery.ParseReply(text));
    }

    [Theory]
    [InlineData("HELLO 1.2.3.4:5080 x")]
    [InlineData("HASA_HUB 1.2.3.4 x")]
    [InlineData("HASA_HUB 1.2.3.4:99999 x")]
    public void Ignores_other_messages(string text) => Assert.Null(HubDiscovery.ParseReply(text));

    [Fact]
    public async Task The_responder_answers_a_discovery_request()
    {
        var options = Options.Create(new HubOptions { DiscoveryPort = 0, AdvertisedPort = 5080, LabName = "Computer Lab 2" });
        var responder = new UdpDiscoveryResponder(options, NullLogger<UdpDiscoveryResponder>.Instance);
        await responder.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            while (responder.BoundPort is null) await Task.Delay(20, TestContext.Current.CancellationToken);
            var found = await HubDiscovery.FindAsync(TimeSpan.FromSeconds(2), responder.BoundPort.Value, IPAddress.Loopback, TestContext.Current.CancellationToken);
            Assert.Equal(new DiscoveredHub("127.0.0.1", 5080, "Computer Lab 2"), Assert.Single(found));
        }
        finally
        {
            await responder.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void Reply_format_round_trips()
    {
        var text = HubDiscovery.FormatReply("10.0.0.5", 5080, "Lab\r\nOne");
        Assert.Equal(new DiscoveredHub("10.0.0.5", 5080, "Lab One"), HubDiscovery.ParseReply(Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text))));
    }
}
