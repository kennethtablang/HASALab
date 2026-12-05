using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Protocol;
using HasaLab.Student.Services;

namespace HasaLab.Student.ViewModels;

/// <summary>Which page the account panel shows.</summary>
public enum AccountScreen
{
    /// <summary>Looking for HASA Hub on the LAN (FR-S-01).</summary>
    Finding,
    /// <summary>No Hub answered: practice still works; type the teacher PC's address or try again.</summary>
    NotFound,
    SignIn,
    /// <summary>FR-S-16, the §3.2 fields.</summary>
    Register,
    /// <summary>After registering: active, or "Pending approval".</summary>
    Registered,
    /// <summary>FR-S-17: forced after a teacher reset, or chosen from Home.</summary>
    ChangePassword,
    /// <summary>§3.3: the account is connected on another PC; ask before disconnecting it.</summary>
    ConfirmTakeover,
    /// <summary>Signed in (Home mode): Join Session, "Waiting for teacher…", Change Password, Sign out.</summary>
    Home,
}

/// <summary>
/// The account panel under the title-bar account button: finding the Hub, registration, sign-in, password changes,
/// joining a session, and the connection indicator (FR-S-01, 02, 04, 16, 17, 21; §3.2–3.4). Hub events arrive on
/// background threads and are passed to the UI thread here, so the rest of the app only sees UI-thread events.
/// </summary>
public sealed partial class AccountViewModel : ObservableObject
{
    /// <summary>§3.3: lab PCs are shared, so Home mode signs out after 5 minutes without input.</summary>
    public static readonly TimeSpan IdleSignOut = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RetryFindEvery = TimeSpan.FromSeconds(30);

    private readonly HubClient _hub;
    private readonly Func<string?> _configuredAddress;
    private readonly SynchronizationContext _ui;
    private DateTime _lastActivity = DateTime.UtcNow;
    private DateTime _lastFindAttempt = DateTime.MinValue;
    private string _pendingPassword = "";

    public AccountViewModel(HubClient hub, Func<string?> configuredAddress)
    {
        _hub = hub;
        _configuredAddress = configuredAddress;
        _ui = SynchronizationContext.Current ?? new SynchronizationContext();
        ManualAddress = configuredAddress() ?? "";

        _hub.StateChanged += state => Post(() => LinkState = state);
        _hub.SignedOutElsewhere += machine => Post(() =>
        {
            ClearSignedIn();
            Screen = AccountScreen.SignIn;
            Notice = null;
            Error = $"You signed in on {machine}, so this PC was signed out.";
            IsOpen = true;
            SessionLeft?.Invoke("You were signed out because your account signed in on another PC.");
        });
        _hub.SessionEnded += summary => Post(() =>
        {
            IsInSession = false;
            SessionLeft?.Invoke(summary);
        });
        _hub.LockScreen += message => Post(() => Locked?.Invoke(message));
        _hub.UnlockScreen += () => Post(() => Unlocked?.Invoke());
        _hub.Broadcast += (message, severity) => Post(() => BroadcastReceived?.Invoke(message, severity));
        _hub.TimerUpdated += timer => Post(() => TimerUpdated?.Invoke(timer));
        _hub.ForceSubmitRequested += reason => Post(() => ForceSubmitRequested?.Invoke(reason));
        _hub.ReleaseLockdown += reason => Post(() => ReleaseLockdown?.Invoke(reason));
        _hub.RevealProblem += id => Post(() => RevealProblem?.Invoke(id));
        _hub.HubAnswered += () => Post(() => HubAnswered?.Invoke());
        _hub.FinalSubmitted += (receipts, error) => Post(() => FinalSubmitted?.Invoke(receipts, error));
        _hub.VerdictReady += report => Post(() => VerdictReady?.Invoke(report));
        _hub.SessionRejoined += result => Post(() => SessionRejoined?.Invoke(result));
        _hub.WorkReturned += notice => Post(() => WorkReturned?.Invoke(notice));
        _hub.UpdateAvailable += notice => Post(() => UpdatePushed?.Invoke(notice));
        _hub.ClarificationAnswered += id => Post(() => ClarificationAnswered?.Invoke(id));
    }

    // ── Events for the shell (always on the UI thread) ─────────────────────────────
    public event Action<JoinSessionResult>? SessionJoined;
    public event Action<string>? SessionLeft;
    public event Action<string?>? Locked;
    public event Action? Unlocked;
    public event Action<string, BroadcastSeverity>? BroadcastReceived;
    public event Action<SessionTimer>? TimerUpdated;
    public event Action<string>? ForceSubmitRequested;
    public event Action<string>? ReleaseLockdown;
    public event Action<int?>? RevealProblem;
    public event Action? HubAnswered;
    public event Action<IReadOnlyList<SubmitReceipt>, string?>? FinalSubmitted;

    /// <summary>
    /// The shell's answer to the Hub's ForceSubmit: the last code of every problem worked on. Runs on the UI thread; the
    /// connection's thread waits for it, so the code is collected before a SessionEnded that may follow.
    /// </summary>
    public Func<IReadOnlyList<SubmitRequest>>? CollectFinalCode
    {
        set => _hub.CollectFinalCode = value is null ? null : () =>
        {
            IReadOnlyList<SubmitRequest> requests = [];
            _ui.Send(_ => requests = value(), null);
            return requests;
        };
    }

    public Task SendCodeAsync(CodeUpdate update) => _hub.SendCodeAsync(update);
    public Task SendRunAsync(RunMirror run) => _hub.SendRunAsync(run);
    public Task SendLockdownAsync(LockdownStatus status) => _hub.SendLockdownAsync(status);
    public Task ReportViolationAsync(HasaLab.Core.Enums.ViolationType type, string? details) => _hub.ReportViolationAsync(type, details);
    public event Action<VerdictReport>? VerdictReady;
    public event Action<JoinSessionResult>? SessionRejoined;

    // My Work (§13.8, FR-S-18–20): Home mode, over HTTP.
    public event Action<WorkReturnedNotice>? WorkReturned;

    /// <summary>§18.3: the teacher pushed a HASA Student update to the lab.</summary>
    public event Action<UpdateNotice>? UpdatePushed;

    /// <summary>The connected Hub's update feed (<c>http://{hub}/update/</c>), if connected.</summary>
    public string? HubUpdateFeed => _hub.UpdateFeed?.AbsoluteUri;
    public event Action<long>? ClarificationAnswered;
    public Task<IReadOnlyList<MyWorkActivity>> GetMyWorkAsync() => _hub.GetMyWorkAsync();
    public Task<MyWorkDetail> GetMyWorkDetailAsync(long submissionId) => _hub.GetMyWorkDetailAsync(submissionId);
    public Task<MyWorkClarification> ClarifyAsync(long submissionId, string message) => _hub.ClarifyAsync(submissionId, message);

    /// <summary>FR-S-09 (throws <see cref="HubClientException"/> with a message for the student).</summary>
    public Task<SubmitReceipt> SubmitAsync(SubmitRequest request) => _hub.SubmitAsync(request);

    public Task<VerdictReport?> GetSubmissionAsync(long submissionId) => _hub.GetSubmissionAsync(submissionId);

    // ── State ──────────────────────────────────────────────────────────────────────
    [ObservableProperty] public partial bool IsOpen { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title))]
    public partial AccountScreen Screen { get; set; } = AccountScreen.Finding;

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SignInCommand), nameof(RegisterCommand), nameof(ChangePasswordCommand),
         nameof(JoinSessionCommand), nameof(FindHubCommand), nameof(ContinueHereCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>A refusal or problem, shown in red.</summary>
    [ObservableProperty] public partial string? Error { get; set; }

    /// <summary>Good news or guidance, shown in blue (e.g. "Pending approval").</summary>
    [ObservableProperty] public partial string? Notice { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusText), nameof(StatusColor), nameof(ButtonLabel))]
    public partial HubLinkState LinkState { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusText), nameof(StatusColor), nameof(HubLabel))]
    public partial bool IsHubFound { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ButtonLabel), nameof(StatusText))]
    public partial bool IsSignedIn { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ButtonLabel))]
    public partial string DisplayName { get; set; } = "";

    [ObservableProperty] public partial string Username { get; set; } = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusText))]
    public partial bool IsInSession { get; set; }

    public string Title => Screen switch
    {
        AccountScreen.Register => "Create your account",
        AccountScreen.Registered => "Account created",
        AccountScreen.ChangePassword => IsPasswordChangeForced ? "Choose a new password" : "Change password",
        AccountScreen.ConfirmTakeover => "Already signed in",
        AccountScreen.Home => DisplayName,
        AccountScreen.NotFound => "HASA Hub not found",
        AccountScreen.Finding => "Looking for HASA Hub…",
        _ => "Sign in",
    };

    public string HubLabel => _hub.Info is { } info && _hub.BaseAddress is { } address
        ? $"{(info.LabName.Length > 0 ? info.LabName : "HASA Hub")} · {address.Authority}"
        : "";

    /// <summary>FR-S-21, in the title bar.</summary>
    public string StatusText => LinkState switch
    {
        HubLinkState.Connected => IsInSession ? "In session" : "Hub connected",
        HubLinkState.Connecting => "Connecting…",
        HubLinkState.Reconnecting => "Reconnecting…",
        _ when IsSignedIn => "Offline",
        _ when IsHubFound => "Hub found",
        _ => "Practice · offline",
    };

    public string StatusColor => LinkState switch
    {
        HubLinkState.Connected => "#22C55E",
        HubLinkState.Connecting or HubLinkState.Reconnecting => "#F59E0B",
        _ when IsHubFound && !IsSignedIn => "#38BDF8",
        _ => "#94A3B8",
    };

    public string ButtonLabel => IsSignedIn ? DisplayName : "Sign in";

    // ── Form fields ────────────────────────────────────────────────────────────────
    [ObservableProperty] public partial string ManualAddress { get; set; }
    [ObservableProperty] public partial string Login { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";

    [ObservableProperty] public partial string StudentNumber { get; set; } = "";
    [ObservableProperty] public partial string LastName { get; set; } = "";
    [ObservableProperty] public partial string FirstName { get; set; } = "";
    [ObservableProperty] public partial string MiddleInitial { get; set; } = "";
    [ObservableProperty] public partial string Email { get; set; } = "";
    [ObservableProperty] public partial string NewUsername { get; set; } = "";
    [ObservableProperty] public partial string RegisterPassword { get; set; } = "";
    [ObservableProperty] public partial string ConfirmPassword { get; set; } = "";
    [ObservableProperty] public partial string EnrollmentCode { get; set; } = "";

    [ObservableProperty] public partial string CurrentPassword { get; set; } = "";
    [ObservableProperty] public partial string NewPassword { get; set; } = "";
    [ObservableProperty] public partial string ConfirmNewPassword { get; set; } = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Title))]
    public partial bool IsPasswordChangeForced { get; set; }

    [ObservableProperty] public partial string TakeoverMachine { get; set; } = "";
    [ObservableProperty] public partial string SessionPin { get; set; } = "";

    /// <summary>"Username defaults to the Student Number" (§3.2), shown as the box's hint.</summary>
    public string UsernameHint => StudentNumber.Trim().Length > 0 ? $"Leave empty to use {StudentNumber.Trim()}" : "Leave empty to use your Student Number";
    partial void OnStudentNumberChanged(string value) => OnPropertyChanged(nameof(UsernameHint));

    // ── Finding the Hub ────────────────────────────────────────────────────────────

    /// <summary>On launch (FR-S-01): the configured address, otherwise a LAN broadcast.</summary>
    public Task StartAsync() => FindHubAsync();

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task FindHubAsync()
    {
        _lastFindAttempt = DateTime.UtcNow;
        IsBusy = true;
        Error = null;
        if (!IsSignedIn) Screen = AccountScreen.Finding;
        try
        {
            var address = ManualAddress.Trim().Length > 0 ? ManualAddress : _configuredAddress();
            var info = await _hub.FindAsync(address, TimeSpan.FromSeconds(2));
            IsHubFound = info is not null;
            if (IsSignedIn) return;
            if (info is null)
            {
                Screen = AccountScreen.NotFound;
                Error = HubClient.ParseAddress(address) is { } tried
                    ? $"No HASA Hub answered at {tried.Authority}."
                    : null;
            }
            else
            {
                Screen = AccountScreen.SignIn;
                Notice = null;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Remembers a typed address for this Windows account and tries it.</summary>
    [RelayCommand]
    private async Task UseAddressAsync()
    {
        var text = ManualAddress.Trim();
        if (text.Length > 0 && HubClient.ParseAddress(text) is null)
        {
            Error = "That isn't an address. Type the teacher PC's name or IP, e.g. 192.168.1.10.";
            return;
        }
        try
        {
            StudentSettings.SaveUserValue("hubAddress", text.Length > 0 ? text : null);
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
        {
            // Still try it for this run.
        }
        await FindHubAsync();
    }

    // ── Sign in (§3.3) ─────────────────────────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SignInAsync()
    {
        if (Login.Trim().Length == 0 || Password.Length == 0)
        {
            Error = "Type your username (or Student Number) and password.";
            return;
        }
        await RunAsync(async () =>
        {
            var response = await _hub.LoginAsync(Login, Password);
            if (response.Role != UserRole.Student)
            {
                await _hub.SignOutAsync();
                Error = "That's a teacher account. Teachers sign in to HASA Console.";
                return;
            }
            _pendingPassword = Password;
            Password = "";
            await AfterLoginAsync(response);
        });
    }

    private async Task AfterLoginAsync(LoginResponse response)
    {
        DisplayName = response.DisplayName;
        Username = response.Username;
        if (response.MustChangePassword)
        {
            // §3.3: a teacher reset; the temporary password must be replaced before anything else.
            IsPasswordChangeForced = true;
            CurrentPassword = _pendingPassword;
            Screen = AccountScreen.ChangePassword;
            Notice = "Your instructor reset your password. Choose a new one to continue.";
            return;
        }
        if (response.ActiveOnMachine is { } machine)
        {
            TakeoverMachine = machine;
            Screen = AccountScreen.ConfirmTakeover;
            return;
        }
        await ConnectAsync();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ContinueHereAsync() => RunAsync(ConnectAsync);

    [RelayCommand]
    private async Task CancelTakeoverAsync()
    {
        await _hub.SignOutAsync();
        ClearSignedIn();
        Screen = AccountScreen.SignIn;
        Notice = $"You're still signed in on {TakeoverMachine}.";
    }

    private async Task ConnectAsync()
    {
        await _hub.ConnectAsync();
        IsSignedIn = true;
        _pendingPassword = "";
        _lastActivity = DateTime.UtcNow;
        Screen = AccountScreen.Home;
        Notice = null;
        OnPropertyChanged(nameof(Title));
    }

    [RelayCommand]
    private async Task ReconnectAsync() => await RunAsync(ConnectAsync);

    [RelayCommand]
    private async Task SignOutAsync()
    {
        if (IsInSession) return;   // Session mode: the session ends first (§3.4)
        await _hub.SignOutAsync();
        ClearSignedIn();
        Screen = IsHubFound ? AccountScreen.SignIn : AccountScreen.NotFound;
        Notice = "You signed out.";
    }

    private void ClearSignedIn()
    {
        IsSignedIn = false;
        IsInSession = false;
        DisplayName = "";
        Username = "";
        Password = "";
        CurrentPassword = NewPassword = ConfirmNewPassword = "";
        _pendingPassword = "";
        SessionPin = "";
        IsPasswordChangeForced = false;
    }

    /// <summary>Any keyboard or mouse input (called by the window).</summary>
    public void NoteActivity() => _lastActivity = DateTime.UtcNow;

    /// <summary>Called every few seconds: idle sign-out in Home mode (§3.3) and a quiet retry while no Hub is found.</summary>
    public async Task TickAsync(DateTime now)
    {
        if (IsSignedIn && !IsInSession && !IsBusy && now - _lastActivity >= IdleSignOut)
        {
            await _hub.SignOutAsync();
            ClearSignedIn();
            Screen = AccountScreen.SignIn;
            Notice = null;
            Error = "You were signed out after 5 minutes without activity.";
            return;
        }
        if (Screen == AccountScreen.NotFound && !IsBusy && !IsOpen && now - _lastFindAttempt >= RetryFindEvery)
            await FindHubAsync();
    }

    // ── Register (§3.2, FR-S-16) ───────────────────────────────────────────────────

    [RelayCommand]
    private void ShowRegister()
    {
        Error = Notice = null;
        Screen = AccountScreen.Register;
    }

    [RelayCommand]
    private void ShowSignIn()
    {
        Error = Notice = null;
        Screen = IsSignedIn ? AccountScreen.Home : IsHubFound ? AccountScreen.SignIn : AccountScreen.NotFound;
        if (!IsPasswordChangeForced) CurrentPassword = NewPassword = ConfirmNewPassword = "";
    }

    /// <summary>§3.2 rules, checked here first so mistakes show without a round trip.</summary>
    public string? RegistrationProblem()
    {
        if (StudentNumber.Trim().Length == 0) return "Type your Student Number.";
        if (LastName.Trim().Length == 0 || FirstName.Trim().Length == 0) return "Type your last name and first name.";
        if (Email.Trim().Length > 0 && !Email.Contains('@')) return "That email address doesn't look right. You can leave it empty.";
        if (PasswordRules.Problem(RegisterPassword) is { } weak) return weak;
        if (RegisterPassword != ConfirmPassword) return "The two passwords don't match.";
        var code = EnrollmentCode.Trim();
        if (code.Length != 8) return "The Section Enrollment Code has 8 characters. Your instructor shows it in class.";
        return null;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RegisterAsync()
    {
        if (RegistrationProblem() is { } problem)
        {
            Error = problem;
            return;
        }
        await RunAsync(async () =>
        {
            var result = await _hub.RegisterAsync(new RegisterRequest(
                StudentNumber.Trim(), LastName.Trim(), FirstName.Trim(),
                MiddleInitial.Trim().TrimEnd('.') is { Length: > 0 } mi ? mi : null,
                Email.Trim() is { Length: > 0 } email ? email : null,
                NewUsername.Trim() is { Length: > 0 } user ? user : null,
                RegisterPassword, EnrollmentCode.Trim().ToUpperInvariant()));

            Login = result.Username;
            RegisterPassword = ConfirmPassword = "";
            Screen = AccountScreen.Registered;
            Notice = result.Status == AccountStatus.Active
                ? $"You're on the class list, so your account is ready. Sign in as {result.Username}."
                : $"Pending approval. {result.Message}";
        });
    }

    // ── Change password (FR-S-17) ──────────────────────────────────────────────────

    [RelayCommand]
    private void ShowChangePassword()
    {
        Error = Notice = null;
        IsPasswordChangeForced = false;
        CurrentPassword = NewPassword = ConfirmNewPassword = "";
        Screen = AccountScreen.ChangePassword;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ChangePasswordAsync()
    {
        if (CurrentPassword.Length == 0) { Error = "Type your current password."; return; }
        if (PasswordRules.Problem(NewPassword) is { } weak) { Error = weak; return; }
        if (NewPassword != ConfirmNewPassword) { Error = "The two new passwords don't match."; return; }
        if (NewPassword == CurrentPassword) { Error = "Choose a password different from the current one."; return; }

        await RunAsync(async () =>
        {
            var wasForced = IsPasswordChangeForced;
            var response = await _hub.ChangePasswordAsync(CurrentPassword, NewPassword);
            CurrentPassword = NewPassword = ConfirmNewPassword = "";
            IsPasswordChangeForced = false;
            if (wasForced)
            {
                _pendingPassword = "";
                await AfterLoginAsync(response);
            }
            else
            {
                // Signing in again replaced the token, so reconnect with it.
                await ConnectAsync();
            }
            Notice = "Your password was changed.";
        });
    }

    // ── Join Session (FR-S-04) ─────────────────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task JoinSessionAsync()
    {
        var pin = new string(SessionPin.Where(char.IsAsciiDigit).ToArray());
        if (pin.Length != 6)
        {
            Error = "The Session PIN has 6 digits. It's on the projector.";
            return;
        }
        await RunAsync(async () =>
        {
            var result = await _hub.JoinSessionAsync(pin);
            SessionPin = "";
            IsInSession = true;
            IsOpen = false;
            Notice = $"Joined {result.Session.ActivityTitle}.";
            SessionJoined?.Invoke(result);
        });
    }

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;

    // ── Helpers ────────────────────────────────────────────────────────────────────

    private bool IsIdle() => !IsBusy;

    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        Error = null;
        Notice = null;
        try
        {
            await action();
        }
        catch (HubClientException e)
        {
            Error = e.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HubLabel));
        }
    }

    private void Post(Action action) => _ui.Post(_ => action(), null);
}
