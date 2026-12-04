using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Principal;
using HasaLab.Core.Enums;
using HasaLab.Core.Security;
using Microsoft.Win32;

namespace HasaLab.Guard.Tests;

// ── Test doubles ───────────────────────────────────────────────────────────────────────────

/// <summary>A clock the test moves by hand; its timers never fire (tests call Scan/Tick themselves).</summary>
public sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;
    public override DateTimeOffset GetUtcNow() => Now;
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) => new NoTimer();

    private sealed class NoTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>An in-memory registry. Hives listed in <see cref="Unloaded"/> behave like a signed-out user's.</summary>
public sealed class FakeRegistry : IRegistryAccess
{
    public ConcurrentDictionary<string, int> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Unloaded { get; } = new(StringComparer.OrdinalIgnoreCase);

    private static string Id(string key, string name) => key + "|" + name;
    public bool HiveAvailable(string key) => !Unloaded.Any(h => key.StartsWith(h, StringComparison.OrdinalIgnoreCase));
    public int? Get(string key, string name) => Values.TryGetValue(Id(key, name), out var v) ? v : null;
    public void Set(string key, string name, int value) => Values[Id(key, name)] = value;
    public void Delete(string key, string name) => Values.TryRemove(Id(key, name), out _);
}

public sealed class FakeProcesses : IProcessControl
{
    public List<ProcessInfo> Running { get; } = [];
    public List<int> Killed { get; } = [];
    public IReadOnlyList<ProcessInfo> Snapshot() { lock (Running) return [.. Running]; }

    public bool Kill(int pid)
    {
        lock (Running)
        {
            Killed.Add(pid);
            return Running.RemoveAll(p => p.Pid == pid) > 0;
        }
    }
}

// ── Offline unlock code (§9.3 fail-safe 3) ─────────────────────────────────────────────────

public class UnlockCodeTests
{
    private static readonly byte[] Secret = [.. Enumerable.Range(1, 20).Select(i => (byte)i)];
    private static readonly DateTimeOffset Noon = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_code_has_eight_digits_and_changes_every_five_minutes()
    {
        var code = UnlockCode.At(Secret, Noon);
        Assert.Matches("^[0-9]{8}$", code);
        Assert.Equal(code, UnlockCode.At(Secret, Noon.AddMinutes(4).AddSeconds(59)));
        Assert.NotEqual(code, UnlockCode.At(Secret, Noon.AddMinutes(5)));
        Assert.NotEqual(code, UnlockCode.At([.. Secret.Reverse()], Noon));
        Assert.Equal(TimeSpan.FromMinutes(3), UnlockCode.ValidFor(Noon.AddMinutes(2)));
        Assert.Equal($"{code[..4]} {code[4..]}", UnlockCode.Format(code));
    }

    [Fact]
    public void A_code_is_accepted_one_step_either_side_and_typed_with_spaces()
    {
        var code = UnlockCode.At(Secret, Noon);
        Assert.True(UnlockCode.Verify(Secret, UnlockCode.Format(code), Noon));
        Assert.True(UnlockCode.Verify(Secret, code, Noon.AddMinutes(6)));     // read just before it changed
        Assert.True(UnlockCode.Verify(Secret, code, Noon.AddMinutes(-4)));    // a PC clock a little behind
        Assert.False(UnlockCode.Verify(Secret, code, Noon.AddMinutes(11)));
        Assert.False(UnlockCode.Verify(Secret, "1234567", Noon));
        Assert.False(UnlockCode.Verify(Secret, null, Noon));
        Assert.False(UnlockCode.Verify([], code, Noon));
    }

    [Fact]
    public void The_lab_secret_is_typed_in_base32_groups()
    {
        var secret = UnlockCode.NewSecret();
        var text = LabSecretText.Encode(secret);
        Assert.Matches("^([A-Z2-7]{4}-)*[A-Z2-7]{1,4}$", text);
        Assert.Equal(secret, LabSecretText.Decode(text));
        Assert.Equal(secret, LabSecretText.Decode(text.ToLowerInvariant().Replace("-", " ")));
        Assert.Null(LabSecretText.Decode("not a secret!"));
        Assert.Null(LabSecretText.Decode("ABCD"));   // too short
    }
}

// ── Process rules and the watchdog (§9.1 layer 4, §9.2) ─────────────────────────────────────

public class ProcessRuleTests
{
    private const int Session = 2, Student = 100;
    private static readonly ProcessRules Rules = new([@"C:\Program Files\HASA Lab"], ["avgui", @"C:\Program Files\ESET\"], @"C:\Windows");

    private static ProcessInfo P(int pid, string name, string? path, int parent = 1, int session = Session) => new(pid, parent, session, name, path);

    private static string? Check(ProcessInfo p, ProcessRules? rules = null, params ProcessInfo[] others) =>
        (rules ?? Rules).Check(p, Session, Student, others.Append(p).Append(P(Student, "HasaStudent", @"C:\Program Files\HASA Lab\HasaStudent.exe"))
            .ToDictionary(x => x.Pid));

    [Fact]
    public void Lab_programs_windows_components_and_the_students_compilers_may_run()
    {
        Assert.Null(Check(P(200, "HasaStudent", @"C:\Program Files\HASA Lab\HasaStudent.exe")));
        Assert.Null(Check(P(201, "dwm", @"C:\Windows\System32\dwm.exe")));
        Assert.Null(Check(P(202, "explorer", @"C:\Windows\explorer.exe")));
        Assert.Null(Check(P(203, "csrss", null)));                                             // protected: no path
        Assert.Null(Check(P(204, "avgui", @"C:\Program Files\AVG\avgui.exe")));                // lab allow list (name)
        Assert.Null(Check(P(205, "egui", @"C:\Program Files\ESET\egui.exe")));                 // lab allow list (folder)
        Assert.Null(Check(P(206, "chrome", @"C:\Program Files\Google\chrome.exe", session: 0)));   // another session: not ours

        // gcc started by HASA Student, cc1 started by gcc, the student's main.exe in a temp folder: all its children.
        var gcc = P(300, "gcc", @"C:\Program Files\HASA Lab\toolchains\gcc.exe", parent: Student);
        var cc1 = P(301, "cc1", @"C:\Program Files\HASA Lab\toolchains\cc1.exe", parent: 300);
        var main = P(302, "main", @"C:\Users\ana\AppData\Local\Temp\hasa\main.exe", parent: Student);
        Assert.Null(Check(cc1, null, gcc));
        Assert.Null(Check(main));
    }

    [Fact]
    public void Other_programs_and_windows_tools_students_could_use_are_ended()
    {
        Assert.Contains("chrome", Check(P(400, "chrome", @"C:\Program Files\Google\Chrome\chrome.exe")));
        Assert.NotNull(Check(P(401, "Code", @"C:\Users\ana\AppData\Local\Programs\Microsoft VS Code\Code.exe")));
        Assert.NotNull(Check(P(402, "cmd", @"C:\Windows\System32\cmd.exe")));
        Assert.NotNull(Check(P(403, "notepad", @"C:\Windows\System32\notepad.exe")));
        Assert.NotNull(Check(P(404, "taskmgr", null)));
        // A program the student starts from their own program is still theirs… but cmd started by an allowed Windows process isn't.
        Assert.NotNull(Check(P(405, "powershell", @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", parent: 201), null,
            P(201, "explorer", @"C:\Windows\explorer.exe")));
        Assert.NotNull(Check(P(406, "explorer", @"C:\Windows\explorer.exe"), new ProcessRules([], null, @"C:\Windows") { BlockExplorer = true }));
    }

    [Fact]
    public void The_watchdog_ends_blocked_programs_once_and_reports_them()
    {
        var processes = new FakeProcesses();
        processes.Running.AddRange([
            P(Student, "HasaStudent", @"C:\Program Files\HASA Lab\HasaStudent.exe"),
            P(201, "dwm", @"C:\Windows\System32\dwm.exe"),
            P(400, "chrome", @"C:\Program Files\Google\chrome.exe"),
        ]);
        var reported = new List<(ProcessInfo, string)>();
        using var watchdog = new ProcessWatchdog(processes, Rules, Session, Student, (p, r) => reported.Add((p, r)));
        watchdog.Start(new ManualClock(DateTimeOffset.UtcNow), useWmi: false);   // starting scans once

        Assert.Equal([400], processes.Killed);
        Assert.Equal("chrome", Assert.Single(reported).Item1.Name);

        processes.Running.Add(P(500, "discord", @"C:\Users\ana\AppData\Local\Discord\Discord.exe"));
        Assert.Equal("discord", Assert.Single(watchdog.Scan()).Name);
        Assert.Empty(watchdog.Scan());
        Assert.Equal([400, 500], processes.Killed);
    }
}

// ── Policy keys and the restore journal (§9.1 layer 3, §9.3 fail-safes 1 and 4) ────────────

public class PolicyJournalTests : IDisposable
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hasa-guard-tests", Guid.NewGuid().ToString("N"));
    private string JournalPath => Path.Combine(_folder, "restore.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Old_values_are_journaled_first_and_put_back_exactly()
    {
        var registry = new FakeRegistry();
        var system = $@"HKEY_USERS\{Sid}\Software\Microsoft\Windows\CurrentVersion\Policies\System";
        registry.Set(system, "DisableTaskMgr", 0);   // the school already had a value: it comes back, not deleted
        var values = PolicyKeys.For(Sid, new GuardPolicy(BlockUsbStorage: true));
        Assert.Contains(values, v => v.Key == PolicyKeys.UsbStorKey && v.Value == 4);
        registry.Set(PolicyKeys.UsbStorKey, "Start", 3);

        new PolicyJournal(JournalPath, registry).Apply(values);
        Assert.True(File.Exists(JournalPath));
        Assert.All(values, v => Assert.Equal(v.Value, registry.Get(v.Key, v.Name)));

        // Applying again (a second session without a release) keeps the original old values.
        new PolicyJournal(JournalPath, registry).Apply(values);

        // "After a crash": a new journal object reads the file and restores.
        Assert.Equal(0, new PolicyJournal(JournalPath, registry).Restore());
        Assert.Equal(0, registry.Get(system, "DisableTaskMgr"));
        Assert.Equal(3, registry.Get(PolicyKeys.UsbStorKey, "Start"));
        Assert.Null(registry.Get(system, "DisableLockWorkstation"));
        Assert.False(File.Exists(JournalPath));
    }

    [Fact]
    public void A_signed_out_users_values_wait_in_the_journal_until_their_hive_is_back()
    {
        var registry = new FakeRegistry();
        var journal = new PolicyJournal(JournalPath, registry);
        journal.Apply(PolicyKeys.For(Sid, new GuardPolicy(BlockUsbStorage: true)));
        registry.Unloaded.Add($@"HKEY_USERS\{Sid}");

        Assert.Equal(5, journal.Restore());                          // USB (machine-wide) is back already
        Assert.Null(registry.Get(PolicyKeys.UsbStorKey, "Start"));
        Assert.True(journal.HasPending);

        registry.Unloaded.Clear();
        Assert.Equal(0, journal.Restore());
        Assert.Empty(registry.Values);
        Assert.False(journal.HasPending);
    }

    [Fact]
    public void A_planted_journal_can_only_restore_the_guards_own_values()
    {
        // The service runs as SYSTEM: a journal entry for any other key, name or value must never be written.
        Directory.CreateDirectory(_folder);
        File.WriteAllText(JournalPath, $$"""
            [
              { "Key": "HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\SomeDriver", "Name": "Start", "Previous": 2 },
              { "Key": "HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon", "Name": "Shell", "Previous": 1 },
              { "Key": "HKEY_USERS\\{{Sid}}\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System", "Name": "EnableLUA", "Previous": 0 },
              { "Key": "HKEY_USERS\\{{Sid}}\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\System", "Name": "DisableTaskMgr", "Previous": 7 },
              { "Key": "{{PolicyKeys.UsbStorKey.Replace("\\", "\\\\")}}", "Name": "Start", "Previous": 0 },
              { "Key": "HKEY_USERS\\{{Sid}}\\Software\\Microsoft\\Windows\\CurrentVersion\\Policies\\Explorer", "Name": "NoClose", "Previous": 0 }
            ]
            """);
        var registry = new FakeRegistry();
        Assert.Equal(0, new PolicyJournal(JournalPath, registry).Restore());
        Assert.Equal(0, Assert.Single(registry.Values).Value);   // only NoClose, a value the Guard itself sets, was put back
        Assert.True(PolicyKeys.IsKnown($@"HKEY_USERS\{Sid}\Software\Microsoft\Windows\CurrentVersion\Policies\System", "DisableTaskMgr", null));
        Assert.False(PolicyKeys.IsKnown($@"HKEY_USERS\{Sid}\Software\Evil\Policies\System", "DisableTaskMgr", null));
    }

    [Fact]
    public void Only_admin_only_folders_are_trusted()
    {
        Directory.CreateDirectory(_folder);
        Assert.False(FolderSecurity.IsAdminOnly(_folder, out var problem));   // the tester's temp folder
        Assert.NotNull(problem);
        Assert.True(FolderSecurity.IsAdminOnly(Environment.GetFolderPath(Environment.SpecialFolder.System), out problem), problem);
    }

    [Fact]
    public void The_real_registry_access_reads_writes_and_deletes_dwords()
    {
        // A throwaway key under the tester's own HKCU; removed afterwards.
        var key = $@"HKEY_CURRENT_USER\Software\HasaLabTests\{Guid.NewGuid():N}";
        var registry = new WindowsRegistry();
        try
        {
            Assert.True(registry.HiveAvailable(key));
            Assert.Null(registry.Get(key, "NoClose"));
            registry.Set(key, "NoClose", 1);
            Assert.Equal(1, registry.Get(key, "NoClose"));
            registry.Delete(key, "NoClose");
            Assert.Null(registry.Get(key, "NoClose"));
            Assert.True(registry.HiveAvailable($@"HKEY_USERS\{WindowsIdentity.GetCurrent().User!.Value}\Software"));
            Assert.False(registry.HiveAvailable(@"HKEY_USERS\S-1-5-21-0-0-0-999999\Software"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\HasaLabTests", throwOnMissingSubKey: false);
        }
    }
}

// ── The engine and its fail-safes (§9.3) ─────────────────────────────────────────────────

public class GuardEngineTests : IDisposable
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private static readonly byte[] Secret = UnlockCode.NewSecret();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hasa-guard-tests", Guid.NewGuid().ToString("N"));
    private readonly ManualClock _clock = new(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeRegistry _registry = new();
    private readonly FakeProcesses _processes = new();
    private readonly HashSet<int> _alive = [100];
    private readonly List<GuardEvent> _events = [];
    private readonly List<string> _log = [];
    private readonly GuardEngine _engine;
    private static readonly GuardClient Client = new(100, 2, Sid);

    public GuardEngineTests()
    {
        _engine = new GuardEngine(Options(), _registry, _processes, _alive.Contains, () => Secret, _clock, _log.Add);
        _engine.Event += _events.Add;
        _processes.Running.Add(new ProcessInfo(100, 1, 2, "HasaStudent", @"C:\Program Files\HASA Lab\HasaStudent.exe"));
    }

    private GuardOptions Options() => new()
    {
        JournalPath = Path.Combine(_folder, "restore.json"),
        HasaFolders = [@"C:\Program Files\HASA Lab"],
        UseWmi = false,
    };

    public void Dispose()
    {
        _engine.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static string TaskMgrKey => $@"HKEY_USERS\{Sid}\Software\Microsoft\Windows\CurrentVersion\Policies\System";

    [Fact]
    public void Engaging_sets_the_policies_and_ends_blocked_programs_and_releasing_undoes_it()
    {
        _processes.Running.Add(new ProcessInfo(400, 1, 2, "chrome", @"C:\Program Files\Google\chrome.exe"));
        _engine.Engage(Client, new GuardPolicy());
        Assert.True(_engine.IsEngaged);
        Assert.Equal(1, _registry.Get(TaskMgrKey, "DisableTaskMgr"));
        Assert.Equal([400], _processes.Killed);
        Assert.Contains(_events, e => e.Kind == GuardEventKind.Violation && e.Violation == ViolationType.BlockedProcess && e.Details!.Contains("chrome"));

        _engine.Release("The session ended");
        Assert.False(_engine.IsEngaged);
        Assert.Empty(_registry.Values);
        Assert.Equal("The session ended", _events.Last(e => e.Kind == GuardEventKind.Released).Message);
    }

    [Fact]
    public void Hasa_Student_closing_releases_the_pc()
    {
        _engine.Engage(Client, new GuardPolicy(StrictExplorer: true));
        _engine.Tick();
        Assert.True(_engine.IsEngaged);
        _alive.Clear();
        _engine.Tick();
        Assert.False(_engine.IsEngaged);
        Assert.Empty(_registry.Values);
        var released = _events.Last();
        Assert.Equal((GuardEventKind.Released, "HASA Student closed", true), (released.Kind, released.Message, released.RestartExplorer));
    }

    [Fact]
    public void Three_minutes_without_hasa_hub_releases_the_pc()
    {
        _engine.Engage(Client, new GuardPolicy());
        _clock.Now += TimeSpan.FromMinutes(2);
        _engine.HubAlive();
        _clock.Now += TimeSpan.FromMinutes(2.5);
        _engine.Tick();
        Assert.True(_engine.IsEngaged);
        _clock.Now += TimeSpan.FromMinutes(1);
        _engine.Tick();
        Assert.False(_engine.IsEngaged);
        Assert.StartsWith("Connection lost", _events.Last().Message);
        Assert.Contains(_log, l => l.Contains("Connection lost"));
    }

    [Fact]
    public void The_teachers_unlock_code_releases_the_pc_and_wrong_codes_are_limited()
    {
        _engine.Engage(Client, new GuardPolicy());
        for (var i = 0; i < GuardEngine.MaxUnlockAttempts; i++) _engine.Unlock("00000000");
        Assert.True(_engine.IsEngaged);
        Assert.Contains("isn't right", _events[^2].Message);

        // Five wrong codes: even the right one waits a minute.
        var code = UnlockCode.At(Secret, _clock.Now);
        _engine.Unlock(code);
        Assert.True(_engine.IsEngaged);
        Assert.StartsWith("Too many wrong codes", _events.Last().Message);

        _clock.Now += TimeSpan.FromMinutes(1.1);
        _engine.Unlock(UnlockCode.Format(UnlockCode.At(Secret, _clock.Now)));
        Assert.False(_engine.IsEngaged);
        Assert.Equal("Unlocked with the teacher's code", _events.Last().Message);
        Assert.Empty(_registry.Values);
    }

    [Fact]
    public void Leftovers_from_a_crash_are_restored_at_start()
    {
        new PolicyJournal(Options().JournalPath, _registry).Apply(PolicyKeys.For(Sid, new GuardPolicy()));
        Assert.True(_engine.HasPendingRestore);
        Assert.Equal(0, _engine.RestorePending());
        Assert.Empty(_registry.Values);

        // A signed-out student's keys are restored by the tick once their hive is back.
        new PolicyJournal(Options().JournalPath, _registry).Apply(PolicyKeys.For(Sid, new GuardPolicy()));
        _registry.Unloaded.Add($@"HKEY_USERS\{Sid}");
        _engine.Tick();
        Assert.True(_engine.HasPendingRestore);
        _registry.Unloaded.Clear();
        _engine.Tick();
        Assert.False(_engine.HasPendingRestore);
        Assert.Empty(_registry.Values);
    }
}

// ── The pipe between HASA Student and HASA Guard ─────────────────────────────────────────

public class GuardPipeTests
{
    [Fact]
    public async Task Hasa_Student_engages_unlocks_and_releases_over_the_pipe()
    {
        var ct = TestContext.Current.CancellationToken;
        var folder = Path.Combine(Path.GetTempPath(), "hasa-guard-tests", Guid.NewGuid().ToString("N"));
        var registry = new FakeRegistry();
        var options = new GuardOptions { PipeName = "HasaLab.Guard.Test." + Guid.NewGuid().ToString("N"), JournalPath = Path.Combine(folder, "restore.json"), UseWmi = false };
        var secret = UnlockCode.NewSecret();
        using var engine = new GuardEngine(options, registry, new FakeProcesses(), _ => true, () => secret, TimeProvider.System, _ => { });
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var serving = new GuardPipeServer(engine, options, _ => { }).RunAsync(stop.Token);

        await using var guard = new GuardConnection(options.PipeName);
        var events = new BlockingCollection<GuardEvent>();
        guard.EventReceived += events.Add;
        Assert.True(await guard.ConnectAsync(TimeSpan.FromSeconds(5), ct));
        GuardEvent Next() => events.TryTake(out var e, TimeSpan.FromSeconds(10)) ? e : throw new TimeoutException("No event from the Guard");

        Assert.False(Next().Engaged);   // status on connect
        await guard.SendAsync(new GuardRequest(GuardRequestKind.Engage, new GuardPolicy()));
        Assert.True(Next().Engaged);
        // The Guard locked down the user on the other end of the pipe: this test's own account and Windows session.
        var me = WindowsIdentity.GetCurrent().User!.Value;
        Assert.Equal(1, registry.Get($@"HKEY_USERS\{me}\Software\Microsoft\Windows\CurrentVersion\Policies\System", "DisableTaskMgr"));

        await guard.SendAsync(new GuardRequest(GuardRequestKind.Unlock, Code: "12345678"));
        Assert.Equal(GuardEventKind.Error, Next().Kind);
        await guard.SendAsync(new GuardRequest(GuardRequestKind.Unlock, Code: UnlockCode.At(secret, DateTimeOffset.UtcNow)));
        var released = Next();
        Assert.Equal((GuardEventKind.Released, "Unlocked with the teacher's code"), (released.Kind, released.Message));
        Assert.Empty(registry.Values);

        await stop.CancelAsync();
        await serving;
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task A_program_that_isnt_hasa_student_is_refused()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new GuardOptions
        {
            PipeName = "HasaLab.Guard.Test." + Guid.NewGuid().ToString("N"),
            JournalPath = Path.Combine(Path.GetTempPath(), "hasa-guard-tests", Guid.NewGuid().ToString("N"), "restore.json"),
            StudentPath = @"C:\Program Files\HASA Lab\HasaStudent.exe",   // this test process isn't it
            UseWmi = false,
        };
        var refused = new TaskCompletionSource();
        using var engine = new GuardEngine(options, new FakeRegistry(), new FakeProcesses(), _ => true, () => null, TimeProvider.System, _ => { });
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var serving = new GuardPipeServer(engine, options, m => { if (m.Contains("refused")) refused.TrySetResult(); }).RunAsync(stop.Token);

        await using var guard = new GuardConnection(options.PipeName);
        await guard.ConnectAsync(TimeSpan.FromSeconds(5), ct);
        await refused.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        await guard.SendAsync(new GuardRequest(GuardRequestKind.Engage, new GuardPolicy()));
        await Task.Delay(300, ct);
        Assert.False(engine.IsEngaged);
        await stop.CancelAsync();
        await serving;
    }
}
