using System.Text.Json;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Judge;
using HasaLab.Protocol;
using HasaLab.Student.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Hub.Tests;

/// <summary>
/// Phase 4: Submit → official judging on the teacher PC (hidden tests too) → saved → VerdictReady (FR-S-09, §13.1),
/// through HASA Student's own <see cref="HubClient"/> and the real built-in compilers.
/// </summary>
public class SubmissionTests(HubFixture hub) : IAsyncLifetime
{
    private static readonly TimeSpan VerdictWait = TimeSpan.FromSeconds(90);
    private readonly List<HubClient> _clients = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    private void RequireCompilers(params LanguageId[] languages)
    {
        hub.RequireHub();
        var runners = hub.Services.GetRequiredService<RunnerFactory>();
        foreach (var language in languages)
            Assert.SkipUnless(runners.Get(language).IsAvailable, $"The built-in {language} compiler isn't installed (run tools\\Get-Toolchains.ps1).");
    }

    private sealed record Seat(HubClient Client, int TeacherId, LabSession Session, int HelloId, int CastingId, JoinSessionResult Joined);

    /// <summary>
    /// A live session with "Hello, HASA!" (Python and Java, 10 points) and the casting problem (Java only, 25 points),
    /// and one signed-in student who has joined it.
    /// </summary>
    private async Task<Seat> JoinedStudentAsync(string tag)
    {
        var ct = TestContext.Current.CancellationToken;
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow(tag + "-1", "Cruz", "Ana", null)]));
        var (activityId, helloId, castingId) = await hub.WithAccountsAsync(async (_, db) =>
        {
            var hello = await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"));
            var casting = await db.Problems.SingleAsync(p => p.ExternalKey == "213-media-library-casting");
            var activity = new Activity { TeacherId = teacher.TeacherId, Title = "Lab " + tag, DurationMinutes = 60, CreatedAt = DateTime.UtcNow };
            activity.Problems.Add(new ActivityProblem { ProblemId = hello.ProblemId, Points = 10, SortOrder = 1, AllowedLanguagesMask = ActivityProblem.MaskOf(LanguageId.Python, LanguageId.Java) });
            activity.Problems.Add(new ActivityProblem { ProblemId = casting.ProblemId, Points = 25, SortOrder = 2, AllowedLanguagesMask = ActivityProblem.MaskOf(LanguageId.Java) });
            db.Activities.Add(activity);
            await db.SaveChangesAsync();
            return (activity.ActivityId, hello.ProblemId, casting.ProblemId);
        });
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activityId, section.SectionId));

        var client = new HubClient("PC-" + tag, "0.4.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        await client.ProbeAsync(hub.Server.BaseAddress, ct);
        await client.RegisterAsync(new RegisterRequest(tag + "-1", "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), ct);
        await client.LoginAsync(tag + "-1", "secret123", ct);
        await client.ConnectAsync(ct);
        var joined = await client.JoinSessionAsync(session.SessionPin, ct);
        return new Seat(client, teacher.TeacherId, session, helloId, castingId, joined);
    }

    private static async Task<VerdictReport> SubmitAndWaitAsync(HubClient client, SubmitRequest request)
    {
        var verdict = new TaskCompletionSource<VerdictReport>();
        void OnVerdict(VerdictReport r) => verdict.TrySetResult(r);
        client.VerdictReady += OnVerdict;
        try
        {
            var receipt = await client.SubmitAsync(request, TestContext.Current.CancellationToken);
            var report = await verdict.Task.WaitAsync(VerdictWait, TestContext.Current.CancellationToken);
            Assert.Equal(receipt.SubmissionId, report.SubmissionId);
            return report;
        }
        finally
        {
            client.VerdictReady -= OnVerdict;
        }
    }

    private Task<string> ReferenceAsync(int problemId, LanguageId language) =>
        hub.WithAccountsAsync(async (_, db) =>
            (await db.ProblemLanguages.SingleAsync(l => l.ProblemId == problemId && l.LanguageId == language)).ReferenceSolution!);

    [Fact]
    public async Task A_correct_program_is_accepted_on_every_test_and_saved()
    {
        RequireCompilers(LanguageId.Python);
        var seat = await JoinedStudentAsync("S1");
        Assert.Empty(seat.Joined.Standings!);

        var report = await SubmitAndWaitAsync(seat.Client, new SubmitRequest(seat.HelloId, LanguageId.Python, await ReferenceAsync(seat.HelloId, LanguageId.Python)));

        Assert.Equal((Verdict.Accepted, 10m, 10m), (report.Verdict, report.Score, report.Points));
        Assert.Equal(report.TotalCount, report.PassedCount);
        Assert.Contains(report.Tests, t => !t.IsSample);                           // hidden tests were judged…
        Assert.All(report.Tests.Where(t => !t.IsSample), t =>                      // …but their contents stay secret
            Assert.True(t.Input is null && t.ExpectedOutput is null && t.ActualOutput is null && t.ErrorOutput is null));
        Assert.All(report.Tests.Where(t => t.IsSample), t => Assert.NotNull(t.ExpectedOutput));

        await hub.WithAccountsAsync(async (_, db) =>
        {
            var saved = await db.Submissions.Include(s => s.Results).SingleAsync(s => s.SubmissionId == report.SubmissionId);
            Assert.Equal((Verdict.Accepted, 10m, LanguageId.Python), (saved.Verdict, saved.Score, saved.LanguageId));
            Assert.Equal(report.TotalCount, saved.Results.Count);
            var title = await db.Problems.Where(p => p.ProblemId == seat.HelloId).Select(p => p.Title).SingleAsync();
            var row = await db.SessionGradebook.SingleAsync(g => g.LabSessionId == seat.Session.LabSessionId && g.Problem == title);
            Assert.Equal(10m, row.BestScore);
            return 0;
        });
    }

    [Fact]
    public async Task A_wrong_answer_reveals_nothing_about_the_hidden_tests()
    {
        RequireCompilers(LanguageId.Python);
        var seat = await JoinedStudentAsync("S2");
        var report = await SubmitAndWaitAsync(seat.Client, new SubmitRequest(seat.HelloId, LanguageId.Python, "print('Hello, World!')\n"));

        Assert.Equal(Verdict.WrongAnswer, report.Verdict);
        Assert.Equal(0m, report.Score);
        var hidden = await hub.WithAccountsAsync((_, db) => db.TestCases.Where(t => t.ProblemId == seat.HelloId && !t.IsSample)
            .Select(t => new { t.Input, t.ExpectedOutput }).ToListAsync());
        Assert.NotEmpty(hidden);
        var sent = JsonSerializer.Serialize(report);
        Assert.All(report.Tests.Where(t => !t.IsSample), t => Assert.Null(t.Input ?? t.ExpectedOutput ?? t.ActualOutput ?? t.ErrorOutput));
        foreach (var t in hidden.Where(t => t.Input.Trim().Length >= 6 && t.ExpectedOutput!.Trim().Length >= 6))   // short ones ("A") match anything
        {
            Assert.DoesNotContain(JsonSerializer.Serialize(t.Input.Trim())[1..^1], sent);
            Assert.DoesNotContain(JsonSerializer.Serialize(t.ExpectedOutput!.Trim())[1..^1], sent);
        }
        var sample = Assert.IsType<TestVerdict>(report.Tests.First(t => t.IsSample), exactMatch: false);
        Assert.Equal("Hello, World!", sample.ActualOutput?.Trim());   // samples show what the program printed
    }

    [Fact]
    public async Task Compile_errors_come_back_with_the_compilers_message()
    {
        RequireCompilers(LanguageId.Java);
        var seat = await JoinedStudentAsync("S3");
        var report = await SubmitAndWaitAsync(seat.Client, new SubmitRequest(seat.HelloId, LanguageId.Java, "public class Main { void broken( }"));
        Assert.Equal(Verdict.CompileError, report.Verdict);
        Assert.False(string.IsNullOrWhiteSpace(report.CompileOutput));
        Assert.Empty(report.Tests);
        Assert.Equal(0m, report.Score);
    }

    [Fact]
    public async Task Class_based_problems_are_judged_with_their_hidden_harness()
    {
        RequireCompilers(LanguageId.Java);
        var seat = await JoinedStudentAsync("S4");
        var report = await SubmitAndWaitAsync(seat.Client, new SubmitRequest(seat.CastingId, LanguageId.Java, await ReferenceAsync(seat.CastingId, LanguageId.Java)));
        Assert.Equal((Verdict.Accepted, 25m), (report.Verdict, report.Score));
    }

    [Fact]
    public async Task Refused_submissions_say_why()
    {
        RequireCompilers(LanguageId.Python);
        var ct = TestContext.Current.CancellationToken;
        var seat = await JoinedStudentAsync("S5");

        async Task<string> Refusal(SubmitRequest r) => (await Assert.ThrowsAsync<HubClientException>(() => seat.Client.SubmitAsync(r, ct))).Message;

        Assert.Equal("Python isn't allowed for this problem.", await Refusal(new SubmitRequest(seat.CastingId, LanguageId.Python, "print(1)")));
        Assert.Equal("That problem isn't part of this activity.", await Refusal(new SubmitRequest(999_999, LanguageId.Python, "print(1)")));
        Assert.Equal("There's no code to submit.", await Refusal(new SubmitRequest(seat.HelloId, LanguageId.Python, "  \n")));
        Assert.Contains("longer than", await Refusal(new SubmitRequest(seat.HelloId, LanguageId.Python, new string('#', SubmissionLimits.MaxSourceChars + 1))));

        // One at a time: a slow program is still being judged when the second click arrives.
        var verdict = new TaskCompletionSource<VerdictReport>();
        seat.Client.VerdictReady += r => verdict.TrySetResult(r);
        await seat.Client.SubmitAsync(new SubmitRequest(seat.HelloId, LanguageId.Python, "import time\ntime.sleep(30)\n"), ct);
        Assert.StartsWith("Your last submission is still being judged", await Refusal(new SubmitRequest(seat.HelloId, LanguageId.Python, "print(1)")));
        Assert.Equal(Verdict.TimeLimitExceeded, (await verdict.Task.WaitAsync(VerdictWait, ct)).Verdict);

        await hub.WithServiceAsync<SessionService, int>(async s => { await s.EndAsync(seat.TeacherId, seat.Session.LabSessionId, ""); return 0; });
        await Task.Delay(500, ct);
        Assert.Contains("ended", await Refusal(new SubmitRequest(seat.HelloId, LanguageId.Python, "print(1)")));
    }

    [Fact]
    public async Task Rejoining_restores_attempts_best_score_and_solved()
    {
        RequireCompilers(LanguageId.Python);
        var ct = TestContext.Current.CancellationToken;
        var seat = await JoinedStudentAsync("S6");
        await SubmitAndWaitAsync(seat.Client, new SubmitRequest(seat.HelloId, LanguageId.Python, "print('nope')\n"));
        var accepted = await SubmitAndWaitAsync(seat.Client, new SubmitRequest(seat.HelloId, LanguageId.Python, await ReferenceAsync(seat.HelloId, LanguageId.Python)));

        var again = await seat.Client.JoinSessionAsync(seat.Session.SessionPin, ct);
        var standing = Assert.Single(again.Standings!);
        Assert.Equal(new ProblemStanding(seat.HelloId, 2, 10m, true, null), standing);

        // The student can fetch their own verdict again…
        var fetched = await seat.Client.GetSubmissionAsync(accepted.SubmissionId, ct);
        Assert.Equal((Verdict.Accepted, accepted.TotalCount), (fetched!.Verdict, fetched.TotalCount));

        // …but nobody else's.
        var other = await JoinedStudentAsync("S6b");
        var e = await Assert.ThrowsAsync<HubClientException>(() => other.Client.GetSubmissionAsync(accepted.SubmissionId, ct));
        Assert.Equal("That submission was not found.", e.Message);
    }

    [Fact]
    public async Task Submissions_left_pending_by_a_restart_are_judged_at_start()
    {
        RequireCompilers(LanguageId.Python);
        var ct = TestContext.Current.CancellationToken;
        var seat = await JoinedStudentAsync("S7");
        var code = await ReferenceAsync(seat.HelloId, LanguageId.Python);
        var id = await hub.WithAccountsAsync(async (_, db) =>
        {
            var seatId = await db.SessionStudents.Where(s => s.LabSessionId == seat.Session.LabSessionId).Select(s => s.SessionStudentId).SingleAsync();
            var orphan = new Submission { SessionStudentId = seatId, ProblemId = seat.HelloId, LanguageId = LanguageId.Python, SourceCode = code, SubmittedAt = DateTime.UtcNow, Verdict = Verdict.Pending };
            db.Submissions.Add(orphan);
            await db.SaveChangesAsync();
            return orphan.SubmissionId;
        });

        var verdict = new TaskCompletionSource<VerdictReport>();
        seat.Client.VerdictReady += r => verdict.TrySetResult(r);
        await hub.Services.GetRequiredService<SubmissionService>().ResumePendingAsync(ct);

        var report = await verdict.Task.WaitAsync(VerdictWait, ct);
        Assert.Equal((id, Verdict.Accepted), (report.SubmissionId, report.Verdict));
    }
}
