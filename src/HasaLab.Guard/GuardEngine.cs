using HasaLab.Core.Enums;
using HasaLab.Core.Security;

namespace HasaLab.Guard;

public sealed class GuardOptions
{
    /// <summary>
    /// Inside HASA Guard's own install folder (under Program Files), which only administrators can change: never a
    /// folder students can write to, since the service (LocalSystem) acts on what it finds here (§9.5).
    /// </summary>
    public static string DataFolder => Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>Old values of every registry value the Guard changed (§9.3 fail-safes 1 and 4).</summary>
    public string JournalPath { get; set; } = Path.Combine(DataFolder, "restore.json");

    /// <summary>The lab secret for offline unlock codes, DPAPI-protected for the machine; readable by SYSTEM and admins only.</summary>
    public string LabSecretPath { get; set; } = Path.Combine(DataFolder, "lab-secret.bin");

    /// <summary>Local log of lockdowns, releases and blocked programs.</summary>
    public string LogPath { get; set; } = Path.Combine(DataFolder, "guard.log");

    /// <summary>The installed HasaStudent.exe: only it may talk to the Guard. Null allows any client (tests only).</summary>
    public string? StudentPath { get; set; }

    /// <summary>HASA Lab's folders (HASA Student, toolchains, sandbox): their programs may run.</summary>
    public List<string> HasaFolders { get; set; } = [];

    /// <summary>Lab-specific allowances: process names or folders (e.g. the antivirus tray app).</summary>
    public List<string> ExtraAllowed { get; set; } = [];

    /// <summary>§9.3 fail-safe 2: with no word from HASA Hub for this long, the lockdown releases itself.</summary>
    public TimeSpan HubTimeout { get; set; } = TimeSpan.FromMinutes(3);

    public bool UseWmi { get; set; } = true;

    public string PipeName { get; set; } = GuardProtocol.PipeName;
}

/// <summary>Who is on the other end of the pipe: HASA Student's process, its Windows session and its user.</summary>
public sealed record GuardClient(int Pid, int SessionId, string UserSid);

/// <summary>
/// HASA Guard's lockdown (§9): engage sets the policy keys (through the journal) and starts the process watchdog;
/// release undoes both. The fail-safes (§9.3) release on their own: HASA Student's process gone, no word from HASA Hub
/// for 3 minutes, or the teacher's offline unlock code. Anything left over from a crash is restored at start and retried
/// until it is (a user's keys can only be restored while that user's hive is loaded).
/// </summary>
public sealed class GuardEngine : IDisposable
{
    public const int MaxUnlockAttempts = 5;
    public static readonly TimeSpan UnlockCooldown = TimeSpan.FromMinutes(1);

    private readonly GuardOptions _options;
    private readonly IRegistryAccess _registry;
    private readonly IProcessControl _processes;
    private readonly Func<int, bool> _isAlive;
    private readonly Func<byte[]?> _labSecret;
    private readonly TimeProvider _clock;
    private readonly Action<string> _log;
    private readonly PolicyJournal _journal;
    private readonly Lock _gate = new();
    private ProcessWatchdog? _watchdog;
    private GuardClient? _client;
    private GuardPolicy? _policy;
    private DateTimeOffset _lastHub;
    private int _wrongCodes;
    private DateTimeOffset _unlockBlockedUntil;

    public GuardEngine(GuardOptions options, IRegistryAccess registry, IProcessControl processes, Func<int, bool> isAlive,
        Func<byte[]?> labSecret, TimeProvider clock, Action<string> log)
    {
        _options = options;
        _registry = registry;
        _processes = processes;
        _isAlive = isAlive;
        _labSecret = labSecret;
        _clock = clock;
        _log = log;
        _journal = new PolicyJournal(options.JournalPath, registry);
    }

    /// <summary>For HASA Student: status, violations, releases. Raised on the Guard's threads.</summary>
    public event Action<GuardEvent>? Event;

    public bool IsEngaged
    {
        get { lock (_gate) return _client is not null; }
    }

    public bool HasPendingRestore => _journal.HasPending;

    /// <summary>§9.3 fail-safe 4: at start (and until it succeeds), put back whatever a previous lockdown left.</summary>
    public int RestorePending()
    {
        lock (_gate)
        {
            if (_client is not null || !_journal.HasPending) return 0;
            var waiting = _journal.Restore();
            _log(waiting == 0 ? "Restored the settings a previous lockdown left behind." : $"{waiting} setting(s) wait for their user to sign in before they can be restored.");
            return waiting;
        }
    }

    public void Engage(GuardClient client, GuardPolicy policy)
    {
        lock (_gate)
        {
            if (_client is not null) ReleaseCore("A new session started", notify: false);
            _journal.Restore();   // anything left over first
            _journal.Apply(PolicyKeys.For(client.UserSid, policy));
            var rules = new ProcessRules(_options.HasaFolders, _options.ExtraAllowed) { BlockExplorer = policy.StrictExplorer };
            _watchdog = new ProcessWatchdog(_processes, rules, client.SessionId, client.Pid, OnBlocked);
            _client = client;
            _policy = policy;
            _lastHub = _clock.GetUtcNow();
            _wrongCodes = 0;
            _watchdog.Start(_clock, _options.UseWmi);
            _log($"Lockdown engaged for session {client.SessionId} (strict: {policy.StrictExplorer}, USB blocked: {policy.BlockUsbStorage}).");
        }
        Event?.Invoke(new GuardEvent(GuardEventKind.Status, Engaged: true, Message: "Lockdown on"));
    }

    public void Release(string reason)
    {
        lock (_gate)
        {
            if (_client is null)
            {
                _journal.Restore();
                return;
            }
            ReleaseCore(reason, notify: true);
        }
    }

    public void HubAlive()
    {
        lock (_gate) _lastHub = _clock.GetUtcNow();
    }

    /// <summary>§9.3 fail-safe 3. Five wrong codes in a row pause unlocking for a minute.</summary>
    public void Unlock(string? code)
    {
        string? error = null;
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (_client is null) error = "This PC isn't locked down.";
            else if (now < _unlockBlockedUntil) error = "Too many wrong codes. Wait a minute, then try again.";
            else if (_labSecret() is not { Length: > 0 } secret) error = "This PC has no lab secret, so unlock codes can't be checked. Ask the technician.";
            else if (!UnlockCode.Verify(secret, code, now))
            {
                if (++_wrongCodes >= MaxUnlockAttempts)
                {
                    _wrongCodes = 0;
                    _unlockBlockedUntil = now + UnlockCooldown;
                }
                error = "That code isn't right. Ask your instructor for the current unlock code.";
                _log("A wrong unlock code was typed.");
            }
            else ReleaseCore("Unlocked with the teacher's code", notify: true);
        }
        if (error is not null) Event?.Invoke(new GuardEvent(GuardEventKind.Error, Engaged: IsEngaged, Message: error));
    }

    /// <summary>Every second: the fail-safes, and restores still waiting for a user's hive.</summary>
    public void Tick()
    {
        lock (_gate)
        {
            if (_client is { } client)
            {
                if (!_isAlive(client.Pid)) ReleaseCore("HASA Student closed", notify: true);
                else if (_clock.GetUtcNow() - _lastHub > _options.HubTimeout)
                    ReleaseCore($"Connection lost: HASA Hub didn't answer for {_options.HubTimeout.TotalMinutes:0} minutes", notify: true);
                return;
            }
        }
        if (_journal.HasPending) RestorePending();
    }

    public GuardEvent Status() => new(GuardEventKind.Status, Engaged: IsEngaged, Message: IsEngaged ? "Lockdown on" : "Lockdown off");

    private void ReleaseCore(string reason, bool notify)
    {
        var strict = _policy?.StrictExplorer == true;
        _watchdog?.Dispose();
        _watchdog = null;
        _client = null;
        _policy = null;
        var waiting = _journal.Restore();
        _log($"Lockdown released: {reason}." + (waiting > 0 ? $" {waiting} setting(s) will be restored when possible." : ""));
        if (notify) Event?.Invoke(new GuardEvent(GuardEventKind.Released, Message: reason, RestartExplorer: strict));
    }

    private void OnBlocked(ProcessInfo process, string reason)
    {
        _log($"Closed {process.Name} (pid {process.Pid}): {reason}");
        Event?.Invoke(new GuardEvent(GuardEventKind.Violation, Engaged: true, Message: reason, Violation: ViolationType.BlockedProcess,
            Details: $"{process.Name} was closed: {reason}"));
    }

    public void Dispose()
    {
        lock (_gate) _watchdog?.Dispose();
    }
}
