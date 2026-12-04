using System.Runtime.ExceptionServices;
using System.Windows.Threading;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Core.Security;
using HasaLab.Guard;
using HasaLab.Hub.Security;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Protocol;
using HasaLab.Student.Lockdown;
using HasaLab.Student.Services;
using HasaLab.Student.ViewModels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Hub.Tests;

/// <summary>
/// Phase 7 lockdown on the HASA Student and HASA Hub side (§9): the blocked keys, which lockdown a PC gets with and
/// without HASA Guard, the teacher seeing unprotected PCs, Emergency Release All and the offline unlock code.
/// Nothing here touches the real registry, processes, keyboard or clipboard.
/// </summary>
public class LockdownTests(HubFixture hub) : IAsyncLifetime
{
    private readonly List<HubClient> _clients = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ── Keys (§9.1 layer 2) ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(KeyFilter.Tab, true, false, false, true)]        // Alt+Tab
    [InlineData(KeyFilter.Tab, false, false, false, false)]      // Tab (jumps between blanks)
    [InlineData(KeyFilter.LeftWin, false, false, false, true)]
    [InlineData(0x44, false, false, true, true)]                 // Win+D
    [InlineData(0x52, false, false, true, true)]                 // Win+R
    [InlineData(KeyFilter.F4, true, false, false, true)]         // Alt+F4
    [InlineData(KeyFilter.F4, false, false, false, false)]
    [InlineData(KeyFilter.Escape, false, true, false, true)]     // Ctrl+Esc, Ctrl+Shift+Esc
    [InlineData(KeyFilter.Escape, true, false, false, true)]     // Alt+Esc
    [InlineData(KeyFilter.Escape, false, false, false, false)]
    [InlineData(KeyFilter.PrintScreen, false, false, false, true)]
    [InlineData(0x43, false, true, false, false)]                // Ctrl+C
    [InlineData(0x56, false, true, false, false)]                // Ctrl+V
    [InlineData(0x41, false, false, false, false)]               // typing
    public void Only_the_escape_keys_are_blocked(int key, bool alt, bool ctrl, bool win, bool blocked) =>
        Assert.Equal(blocked, KeyFilter.Blocks(key, alt, ctrl, win));

    // ── Which lockdown a PC gets (FR-S-03) ───────────────────────────────────────────────

    /// <summary>Runs <paramref name="work"/> on an STA thread with a WPF dispatcher, as the app does.</summary>
    private static T OnDispatcher<T>(Func<Task<T>> work)
    {
        T? result = default;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            var frame = new DispatcherFrame();
            _ = dispatcher.InvokeAsync(async () =>
            {
                try { result = await work(); }
                catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
                finally { frame.Continue = false; }
            });
            Dispatcher.PushFrame(frame);
            dispatcher.InvokeShutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
        return result!;
    }

    private static readonly SessionPolicies Policies = new(false, false, ShieldTrigger.OnAccepted, null, StrictLockdown: true);

    private static LockdownViewModel NewLockdown(LockdownMode mode, string pipeName) =>
        new(new AccountViewModel(new HubClient("PC-T", "0.7.0"), () => null), (mode, false), () => new GuardConnection(pipeName), clearClipboard: () => { });

    [Fact]
    public void Without_hasa_guard_the_lab_setting_decides()
    {
        var missingPipe = "HasaLab.Guard.Missing." + Guid.NewGuid().ToString("N");
        var states = OnDispatcher(async () =>
        {
            var auto = NewLockdown(LockdownMode.Auto, missingPipe);
            await auto.EnterAsync(Policies);
            var on = NewLockdown(LockdownMode.On, missingPipe);
            await on.EnterAsync(Policies);
            var kiosk = on.IsKiosk;
            await on.LeaveAsync();
            var off = NewLockdown(LockdownMode.Off, missingPipe);
            await off.EnterAsync(Policies);
            return (auto.State, auto.IsKiosk, kiosk, on.State, off.State, off.Detail);
        });
        Assert.Equal((LockdownState.Unprotected, false), (states.Item1, states.Item2));   // auto: unprotected, the teacher is told
        Assert.True(states.kiosk);                                                          // on: kiosk window and key hook anyway
        Assert.Equal(LockdownState.Off, states.Item4);
        Assert.Equal(LockdownState.Unprotected, states.Item5);
        Assert.Contains("turned off", states.Detail);
    }

    [Fact]
    public void With_hasa_guard_a_session_locks_down_and_the_unlock_code_goes_through_the_guard()
    {
        var folder = Path.Combine(Path.GetTempPath(), "hasa-guard-tests", Guid.NewGuid().ToString("N"));
        var options = new GuardOptions { PipeName = "HasaLab.Guard.Test." + Guid.NewGuid().ToString("N"), JournalPath = Path.Combine(folder, "restore.json"), UseWmi = false };
        var registry = new InMemoryRegistry();
        var secret = UnlockCode.NewSecret();
        using var engine = new GuardEngine(options, registry, new NoProcesses(), _ => true, () => secret, TimeProvider.System, _ => { });
        using var stop = new CancellationTokenSource();
        var serving = new GuardPipeServer(engine, options, _ => { }).RunAsync(stop.Token);
        try
        {
            var result = OnDispatcher(async () =>
            {
                var lockdown = NewLockdown(LockdownMode.Auto, options.PipeName);
                await lockdown.EnterAsync(Policies);
                var locked = (lockdown.State, lockdown.IsKiosk, lockdown.CanUnlock, engine.IsEngaged);

                lockdown.OpenUnlockCommand.Execute(null);
                lockdown.UnlockCode = "1111 2222";
                await lockdown.UnlockCommand.ExecuteAsync(null);
                for (var i = 0; i < 50 && lockdown.UnlockError is null; i++) await Task.Delay(100);
                var wrong = lockdown.UnlockError;

                lockdown.UnlockCode = UnlockCode.Format(UnlockCode.At(secret, DateTimeOffset.UtcNow));
                await lockdown.UnlockCommand.ExecuteAsync(null);
                for (var i = 0; i < 50 && lockdown.State != LockdownState.Released; i++) await Task.Delay(100);
                return (locked, wrong, lockdown.State, lockdown.IsKiosk, lockdown.Detail, lockdown.IsUnlockOpen);
            });
            Assert.Equal((LockdownState.Locked, true, true, true), result.locked);
            Assert.Contains("isn't right", result.wrong);
            Assert.Equal((LockdownState.Released, false, "Unlocked with the teacher's code", false), (result.State, result.IsKiosk, result.Detail, result.IsUnlockOpen));
            Assert.False(engine.IsEngaged);
            Assert.Empty(registry.Values);
        }
        finally
        {
            stop.Cancel();
            serving.Wait(TimeSpan.FromSeconds(5));
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class InMemoryRegistry : IRegistryAccess
    {
        public Dictionary<string, int> Values { get; } = [];
        public bool HiveAvailable(string key) => true;
        public int? Get(string key, string name) => Values.TryGetValue(key + "|" + name, out var v) ? v : null;
        public void Set(string key, string name, int value) => Values[key + "|" + name] = value;
        public void Delete(string key, string name) => Values.Remove(key + "|" + name);
    }

    private sealed class NoProcesses : IProcessControl
    {
        public IReadOnlyList<ProcessInfo> Snapshot() => [];
        public bool Kill(int pid) => false;
    }

    // ── The teacher's side (FR-T-11, FR-T-18, §9.3) ──────────────────────────────────────

    private async Task<(Teacher Teacher, LabSession Session, HubClient Client)> JoinedAsync(string tag, string number)
    {
        var (teacher, section) = await hub.CreateTeacherAsync(tag);
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId, [new ClassListRow(number, "Cruz", "Ana", null)]));
        var hello = await hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId);
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Lockdown " + tag, 45, false, false, ShieldTrigger.OnAccepted, [new ActivityProblemDraft(hello, 10, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        var client = new HubClient("PC-" + number, "0.7.0", () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        await client.ProbeAsync(hub.Server.BaseAddress, Ct);
        await client.RegisterAsync(new RegisterRequest(number, "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), Ct);
        await client.LoginAsync(number, "secret123", Ct);
        await client.ConnectAsync(Ct);
        await client.JoinSessionAsync(session.SessionPin, Ct);
        return (teacher, session, client);
    }

    [Fact]
    public async Task The_teacher_sees_which_pcs_are_locked_down_and_can_release_them_all()
    {
        hub.RequireHub();
        var (teacher, session, ana) = await JoinedAsync("LK1", "K1-1");

        await ana.SendLockdownAsync(new LockdownStatus(LockdownState.Unprotected, "HASA Guard isn't installed on this PC"));
        var seat = await PollAsync(async () =>
        {
            var snapshot = await hub.WithServiceAsync<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(teacher.TeacherId, session.LabSessionId));
            return snapshot.Seats.Single() is { Lockdown.State: LockdownState.Unprotected } s ? s : null;
        });
        Assert.Equal("HASA Guard isn't installed on this PC", seat.Lockdown!.Detail);

        var released = new TaskCompletionSource<string>();
        ana.ReleaseLockdown += r => released.TrySetResult(r);

        // Another teacher's Emergency Release All doesn't reach this class.
        var (other, _) = await hub.CreateTeacherAsync("LK1b");
        await hub.WithServiceAsync<SessionService, int>(s => s.EmergencyReleaseAllAsync(other.TeacherId));
        await Task.Delay(500, Ct);
        Assert.False(released.Task.IsCompleted);
        var told = await hub.WithServiceAsync<SessionService, int>(s => s.EmergencyReleaseAllAsync(teacher.TeacherId));
        Assert.True(told >= 1);
        Assert.Contains("released the lockdown", await released.Task.WaitAsync(TimeSpan.FromSeconds(15), Ct));
    }

    [Fact]
    public async Task The_lab_secret_is_made_once_and_gives_the_codes_guard_accepts()
    {
        hub.RequireHub();
        var store = hub.Services.GetRequiredService<LabSecretStore>();
        var now = DateTimeOffset.UtcNow;
        var (code, validFor) = store.Current(now);
        Assert.Equal(UnlockCode.At(store.Secret, now), code);
        Assert.InRange(validFor, TimeSpan.Zero, UnlockCode.Step);
        Assert.Equal(store.Secret, LabSecretText.Decode(store.Text));
        Assert.False(store.WasReplaced);

        // A second store (e.g. HASA Console restarted) reads the same secret back from the database.
        var again = new LabSecretStore(hub.Services.GetRequiredService<IDbContextFactory<HasaLab.Data.HasaLabDbContext>>(),
            hub.Services.GetRequiredService<ISecretProtector>());
        Assert.Equal(store.Secret, again.Secret);
        Assert.True(UnlockCode.Verify(again.Secret, code, now));
        await Task.CompletedTask;
    }

    private static async Task<T> PollAsync<T>(Func<Task<T?>> probe) where T : class
    {
        for (var i = 0; i < 100; i++)
        {
            if (await probe() is { } value) return value;
            await Task.Delay(100, Ct);
        }
        throw new TimeoutException();
    }
}
