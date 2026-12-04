using System.Runtime.ExceptionServices;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Judge;
using HasaLab.Mentor;
using HasaLab.Protocol;
using HasaLab.Student.Models;
using HasaLab.Student.Services;
using HasaLab.Student.ViewModels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Tests;

/// <summary>Phase 8 Privacy Shield (§10): hiding the code for real, keeping it hidden across restarts, and the teacher's reveal.</summary>
public class PrivacyShieldTests(HubFixture hub) : IAsyncLifetime, IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hasa-shield-tests", Guid.NewGuid().ToString("N"));
    private readonly List<HubClient> _clients = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static void OnSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }

    private WorkspaceViewModel NewWorkspace()
    {
        var problem = SessionProblems.FromSession(new StudentProblem(7, "Sum", "Add two numbers.", "P2", "Variables", DifficultyLevel.SuperEasy,
            ProblemType.WriteProgram, 1000, 256, 10m, 3, [new StudentSample("1 2\n", "3\n", CompareMode.IgnoreTrailingWhitespace)],
            [new StudentProblemLanguage(LanguageId.Python, "a, b = map(int, input().split())\n", null, null)]), 3);
        var options = new JudgeOptions();
        return new WorkspaceViewModel(new JudgeEngine(new RunnerFactory(HasaLab.Judge.Toolchains.ToolchainLocator.Load(), options), options),
            new ThemeService(), problem, new MentorRouter(new HasaLab.Mentor.MentorSettings()), new ProgressStore(Path.Combine(_folder, "progress.json")),
            new CodeDraftStore(Path.Combine(_folder, "drafts")), isGradedSession: true,
            submit: _ => Task.FromResult(new SubmitReceipt(1, 0, 7)), points: 10m);
    }

    [Fact]
    public void Shielded_code_leaves_the_editor_and_running_or_submitting_it_is_off() => OnSta(() =>
    {
        var workspace = NewWorkspace();
        workspace.Document.Text = "a, b = map(int, input().split())\nprint(a + b)\n";
        Assert.Same(workspace.Document, workspace.EditorDocument);

        workspace.Shield("solved", "10 / 10");
        Assert.True(workspace.IsCodeHidden);
        Assert.NotSame(workspace.Document, workspace.EditorDocument);
        Assert.Equal("", workspace.EditorDocument.Text);                 // not blurred: gone
        Assert.Equal("✅ Problem 3 solved", workspace.ShieldTitle);
        Assert.False(workspace.RunCommand.CanExecute(null));
        Assert.False(workspace.SubmitCommand.CanExecute(null));
        Assert.Contains("print(a + b)", workspace.CurrentCode().SourceCode);   // the teacher still sees it live
        Assert.NotNull(workspace.FinalSubmission());                          // and it can still be collected

        workspace.Unshield();
        workspace.IsTemporarilyHidden = true;                                 // idle or F12
        Assert.Equal("", workspace.EditorDocument.Text);
        workspace.IsTemporarilyHidden = false;
        Assert.Same(workspace.Document, workspace.EditorDocument);
        Assert.True(workspace.SubmitCommand.CanExecute(null));
    });

    [Fact]
    public void Shields_survive_a_restart_and_a_reveal_is_final()
    {
        var path = Path.Combine(_folder, "shield.json");
        var store = new ShieldStore(path);
        Assert.True(store.Shield(7, "solved"));
        Assert.True(store.Shield(8, "submitted"));

        var reopened = new ShieldStore(path);
        Assert.Equal("solved", reopened.Shielded[7]);
        reopened.Reveal(7);

        var again = new ShieldStore(path);
        Assert.False(again.Shielded.ContainsKey(7));
        Assert.True(again.IsRevealed(7));
        Assert.False(again.Shield(7, "solved"));   // a later Accepted on the same problem doesn't hide it again
        Assert.True(again.Shielded.ContainsKey(8));
    }

    [Fact]
    public async Task The_teacher_can_reveal_a_students_hidden_code()
    {
        hub.RequireHub();
        var ct = TestContext.Current.CancellationToken;
        var (teacher, section) = await hub.CreateTeacherAsync("PS1");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow("S8-1", "Cruz", "Ana", null)]));
        var hello = await hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId);
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Shield", 45, false, false, ShieldTrigger.OnAccepted, [new ActivityProblemDraft(hello, 10, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        var ana = new HubClient("PC-S8", "0.8.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(ana);
        await ana.ProbeAsync(hub.Server.BaseAddress, ct);
        await ana.RegisterAsync(new RegisterRequest("S8-1", "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), ct);
        await ana.LoginAsync("S8-1", "secret123", ct);
        await ana.ConnectAsync(ct);
        var joined = await ana.JoinSessionAsync(session.SessionPin, ct);
        Assert.Equal(ShieldTrigger.OnAccepted, joined.Session.Policies.ShieldTrigger);
        var seat = await hub.WithAccountsAsync((_, db) => db.SessionStudents.Where(s => s.LabSessionId == session.LabSessionId).Select(s => s.SessionStudentId).SingleAsync());

        var revealed = new TaskCompletionSource<int?>();
        ana.RevealProblem += id => revealed.TrySetResult(id);
        await hub.WithServiceAsync<SessionService, bool>(async s => { await s.RevealShieldAsync(teacher.TeacherId, session.LabSessionId, seat); return true; });
        Assert.Null(await revealed.Task.WaitAsync(TimeSpan.FromSeconds(15), ct));   // null: every problem

        var (other, _) = await hub.CreateTeacherAsync("PS1b");
        await Assert.ThrowsAsync<AccountException>(() => hub.WithServiceAsync<SessionService, bool>(async s =>
        {
            await s.RevealShieldAsync(other.TeacherId, session.LabSessionId, seat);
            return true;
        }));
    }
}
