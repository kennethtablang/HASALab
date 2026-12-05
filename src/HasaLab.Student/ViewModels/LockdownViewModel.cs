using System.Diagnostics;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Guard;
using HasaLab.Protocol;
using HasaLab.Student.Services;

namespace HasaLab.Student.ViewModels;

/// <summary>
/// FR-S-03 / §9: the lockdown during a session. With HASA Guard running (installed with HASA Student on lab PCs) the
/// session engages the full lockdown: the Guard's policies and process watchdog, plus this app's kiosk window on every
/// monitor and its keyboard hook. Without the Guard the lab setting decides: <c>"auto"</c> (default) runs the session
/// unlocked and tells the teacher the PC is unprotected; <c>"on"</c> still uses the kiosk window and keyboard hook.
/// The fail-safes (§9.3) release it: the teacher's unlock code, Emergency Release All, or 3 minutes without HASA Hub.
/// </summary>
public sealed partial class LockdownViewModel : ObservableObject
{
    private readonly AccountViewModel _account;
    private readonly Func<GuardConnection> _newGuard;
    private readonly (LockdownMode Mode, bool BlockUsbStorage) _setting;
    private readonly DispatcherTimer _failSafe = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly Dispatcher _ui;
    private readonly Action _clearClipboard;
    private GuardConnection? _guard;
    private TaskCompletionSource<bool>? _engaged;
    private DateTime _lastHub;

    /// <summary>Without HASA Guard, the kiosk releases itself after this long without HASA Hub (§9.3 fail-safe 2).</summary>
    public static readonly TimeSpan HubTimeout = TimeSpan.FromMinutes(3);

    /// <param name="clearClipboard">Tests pass a no-op, so running them doesn't empty the tester's clipboard.</param>
    public LockdownViewModel(AccountViewModel account, (LockdownMode Mode, bool BlockUsbStorage) setting, Func<GuardConnection>? newGuard = null,
        Action? clearClipboard = null)
    {
        _clearClipboard = clearClipboard ?? ClearClipboard;
        _account = account;
        _setting = setting;
        _newGuard = newGuard ?? (() => new GuardConnection());
        _ui = Dispatcher.CurrentDispatcher;
        _account.ReleaseLockdown += reason => _ = ReleaseAsync(LockdownState.Released, reason, tellGuard: true);
        _account.HubAnswered += () =>
        {
            _lastHub = DateTime.UtcNow;
            if (_guard is { IsConnected: true } guard) _ = guard.SendAsync(new GuardRequest(GuardRequestKind.HubAlive));
        };
        _account.SessionRejoined += _ => Report();
        _failSafe.Tick += (_, _) =>
        {
            if (State == LockdownState.KioskOnly && DateTime.UtcNow - _lastHub > HubTimeout)
                _ = ReleaseAsync(LockdownState.Released, "Connection lost: HASA Hub didn't answer for 3 minutes", tellGuard: false);
        };
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsKiosk), nameof(CanUnlock), nameof(Label))]
    public partial LockdownState State { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Label))] public partial string? Detail { get; set; }

    /// <summary>The window covers every monitor and the keyboard hook is on.</summary>
    public bool IsKiosk => State is LockdownState.Locked or LockdownState.KioskOnly;

    /// <summary>The unlock code needs HASA Guard (it holds the lab secret).</summary>
    public bool CanUnlock => State == LockdownState.Locked;

    public string Label => State switch
    {
        LockdownState.Locked => "🛡 Locked down",
        LockdownState.KioskOnly => "🛡 Full screen",
        LockdownState.Released => "Lockdown released",
        _ => "",
    };

    [ObservableProperty] public partial bool IsUnlockOpen { get; set; }
    [ObservableProperty] public partial string UnlockCode { get; set; } = "";
    [ObservableProperty] public partial string? UnlockError { get; set; }

    /// <summary>A session started: lock down as far as this PC allows, then tell the teacher.</summary>
    public async Task EnterAsync(SessionPolicies policies)
    {
        _lastHub = DateTime.UtcNow;
        if (_setting.Mode == LockdownMode.Off)
        {
            Set(LockdownState.Unprotected, "Lockdown is turned off on this PC");
            return;
        }
        var guard = _guard ??= NewGuard();
        if (await guard.ConnectAsync(TimeSpan.FromMilliseconds(500)) && await EngageAsync(guard, policies))
        {
            _clearClipboard();
            Set(LockdownState.Locked, null);
        }
        else if (guard.IsConnected && _setting.Mode != LockdownMode.On)
        {
            Set(LockdownState.Unprotected, "HASA Guard didn't lock down this PC");
        }
        else if (_setting.Mode == LockdownMode.On)
        {
            _clearClipboard();
            Set(LockdownState.KioskOnly, "HASA Guard isn't running: full screen and keyboard lock only");
        }
        else
        {
            Set(LockdownState.Unprotected, "HASA Guard isn't installed on this PC");
        }
        _failSafe.Start();
    }

    /// <summary>Asks HASA Guard to lock down, and only reports "locked" once it confirms (2 s at most).</summary>
    private async Task<bool> EngageAsync(GuardConnection guard, SessionPolicies policies)
    {
        var engaged = _engaged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!await guard.SendAsync(new GuardRequest(GuardRequestKind.Engage, new GuardPolicy(policies.StrictLockdown, _setting.BlockUsbStorage))))
            return false;
        var done = await Task.WhenAny(engaged.Task, Task.Delay(TimeSpan.FromSeconds(2)));
        _engaged = null;
        return done == engaged.Task && engaged.Task.Result;
    }

    /// <summary>The session ended (or the student left it).</summary>
    public Task LeaveAsync() => ReleaseAsync(LockdownState.Off, null, tellGuard: true);

    [RelayCommand]
    private void OpenUnlock()
    {
        UnlockCode = "";
        UnlockError = null;
        IsUnlockOpen = true;
    }

    [RelayCommand] private void CancelUnlock() => IsUnlockOpen = false;

    /// <summary>§9.3 fail-safe 3: HASA Guard checks the teacher's code and releases the PC if it's right.</summary>
    [RelayCommand]
    private async Task UnlockAsync()
    {
        if (_guard is not { IsConnected: true } guard)
        {
            UnlockError = "HASA Guard isn't running, so unlock codes can't be checked on this PC.";
            return;
        }
        UnlockError = null;
        if (!await guard.SendAsync(new GuardRequest(GuardRequestKind.Unlock, Code: UnlockCode)))
            UnlockError = "HASA Guard didn't answer. Try again.";
    }

    /// <summary>HASA Guard's answers about an update install (§18.3), on the UI thread.</summary>
    public event Action<GuardEvent>? UpdateEvent;

    /// <summary>
    /// §18.3: asks HASA Guard to install the update at <paramref name="feed"/>. Uses the same pipe as the lockdown (the
    /// Guard serves one HASA Student at a time). False when HASA Guard isn't running.
    /// </summary>
    public async Task<bool> RequestUpdateInstallAsync(string feed)
    {
        var guard = _guard ??= NewGuard();
        return await guard.ConnectAsync(TimeSpan.FromMilliseconds(500))
               && await guard.SendAsync(new GuardRequest(GuardRequestKind.InstallUpdate, Feed: feed));
    }

    private GuardConnection NewGuard()
    {
        var guard = _newGuard();
        guard.EventReceived += e => _ui.BeginInvoke(() => OnGuardEvent(e));
        return guard;
    }

    private void OnGuardEvent(GuardEvent e)
    {
        switch (e.Kind)
        {
            case GuardEventKind.Status when e.Engaged:
                _engaged?.TrySetResult(true);
                break;
            case GuardEventKind.Violation when e.Violation is { } type:
                _ = _account.ReportViolationAsync(type, e.Details);
                break;
            case GuardEventKind.Released:
                if (e.RestartExplorer) RestartExplorer();
                if (State != LockdownState.Off) _ = ReleaseAsync(LockdownState.Released, e.Message, tellGuard: false);
                break;
            case GuardEventKind.UpdateProgress or GuardEventKind.UpdateReady or GuardEventKind.UpdateFailed:
                UpdateEvent?.Invoke(e);
                break;
            case GuardEventKind.Error when IsUnlockOpen:
                UnlockError = e.Message;
                break;
        }
    }

    private async Task ReleaseAsync(LockdownState next, string? reason, bool tellGuard)
    {
        _failSafe.Stop();
        if (tellGuard && _guard is { IsConnected: true } guard)
            await guard.SendAsync(new GuardRequest(GuardRequestKind.Release, Reason: reason ?? "The session ended"));
        IsUnlockOpen = false;
        if (State == LockdownState.Off && next == LockdownState.Released) return;   // nothing was locked
        Set(next, reason);
    }

    private void Set(LockdownState state, string? detail)
    {
        State = state;
        Detail = detail;
        Report();
    }

    private void Report()
    {
        if (State != LockdownState.Off) _ = _account.SendLockdownAsync(new LockdownStatus(State, Detail));
    }

    /// <summary>§9.1 layer 5: nothing copied before the session can be pasted into it.</summary>
    private static void ClearClipboard()
    {
        try
        {
            System.Windows.Clipboard.Clear();
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Another app holds the clipboard; the paste guard still blocks outside text.
        }
    }

    /// <summary>After a strict session (Explorer closed, §9.1 layer 6) the desktop and taskbar come back.</summary>
    private static void RestartExplorer()
    {
        try
        {
            if (Process.GetProcessesByName("explorer").Length == 0)
                Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
        }
    }
}
