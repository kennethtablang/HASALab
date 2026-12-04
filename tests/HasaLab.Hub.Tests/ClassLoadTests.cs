using System.Collections.Concurrent;
using System.Diagnostics;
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
/// A whole class at once (Phase 13 readiness): 40 students sign in, join the same session, stream their code, mirror
/// a Run and submit within seconds of each other. Every one must be judged and seen by the teacher.
/// </summary>
public class ClassLoadTests(HubFixture hub) : IAsyncLifetime
{
    public const int ClassSize = 40;
    private readonly ConcurrentBag<HubClient> _clients = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    [Fact]
    [Trait("Category", "Load")]
    public async Task A_class_of_40_joins_streams_code_and_submits_at_once()
    {
        hub.RequireHub();
        Assert.SkipUnless(hub.Services.GetRequiredService<RunnerFactory>().Get(LanguageId.Python).IsAvailable, "The built-in Python isn't installed.");
        var ct = TestContext.Current.CancellationToken;
        var (teacher, section) = await hub.CreateTeacherAsync("LOAD");
        var numbers = Enumerable.Range(1, ClassSize).Select(i => $"LD-{i:00}").ToList();
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [.. numbers.Select(n => new ClassListRow(n, "Student", n, null))]));
        var hello = await hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId);
        var reference = await hub.WithAccountsAsync(async (_, db) =>
            (await db.ProblemLanguages.SingleAsync(l => l.ProblemId == hello && l.LanguageId == LanguageId.Python)).ReferenceSolution!);
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Load", 45, false, false, ShieldTrigger.OnAccepted, [new ActivityProblemDraft(hello, 10, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));

        var verdicts = new ConcurrentDictionary<string, VerdictReport>();
        var clock = Stopwatch.StartNew();

        // Everyone at once, as when a teacher says "join now" and then "submit".
        await Task.WhenAll(numbers.Select(async number =>
        {
            var client = new HubClient("PC-" + number, "0.9.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
            _clients.Add(client);
            var done = new TaskCompletionSource<VerdictReport>(TaskCreationOptions.RunContinuationsAsynchronously);
            client.VerdictReady += r => done.TrySetResult(r);
            await client.ProbeAsync(hub.Server.BaseAddress, ct);
            await client.RegisterAsync(new RegisterRequest(number, "Student", number, null, null, null, "secret123", section.EnrollmentCode), ct);
            await client.LoginAsync(number, "secret123", ct);
            await client.ConnectAsync(ct);
            await client.JoinSessionAsync(session.SessionPin, ct);
            await client.SendCodeAsync(new CodeUpdate(hello, LanguageId.Python, "name = input()\n"));
            await client.SendCodeAsync(new CodeUpdate(hello, LanguageId.Python, reference));
            await client.SendRunAsync(new RunMirror(hello, LanguageId.Python, "Samples passed 2/2", 2, 2, "Hello, Juan! Welcome to HASA Lab."));
            await client.SubmitAsync(new SubmitRequest(hello, LanguageId.Python, reference), ct);
            verdicts[number] = await done.Task.WaitAsync(TimeSpan.FromMinutes(8), ct);
        }));
        var elapsed = clock.Elapsed;
        TestContext.Current.SendDiagnosticMessage($"{ClassSize} students joined, streamed, submitted and were judged in {elapsed.TotalSeconds:0} s.");

        Assert.Equal(ClassSize, verdicts.Count);
        Assert.All(verdicts.Values, v => Assert.Equal(Verdict.Accepted, v.Verdict));

        var snapshot = await hub.WithServiceAsync<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId));
        Assert.Equal(ClassSize, snapshot.Seats.Count(s => s.State == SeatState.Online));
        Assert.All(snapshot.Seats, s => Assert.Equal((1, 10m), (s.Solved, s.Score)));
        var seats = snapshot.Seats.Select(s => s.SessionStudentId!.Value).ToList();
        var live = await hub.WithServiceAsync<MonitorService, IReadOnlyList<LiveCodeView>>(m => m.LiveCodeAsync(teacher.TeacherId, session.LabSessionId, seats));
        Assert.All(live, v => Assert.Equal(reference, v.Code?.Code));
        Assert.All(live, v => Assert.Equal(2, v.Run?.Passed));
        Assert.Equal(ClassSize, await hub.WithAccountsAsync((_, db) => db.CodeSnapshots.CountAsync(c => c.SessionStudent.LabSessionId == session.LabSessionId)));
    }
}
