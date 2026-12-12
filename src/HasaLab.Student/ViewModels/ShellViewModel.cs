using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Judge;
using HasaLab.Mentor;
using HasaLab.Protocol;
using HasaLab.Student.Models;
using HasaLab.Student.Services;

namespace HasaLab.Student.ViewModels;

/// <summary>
/// The window: title bar (problem, account, ⓘ Info, theme), banners, the problem list and the workspace of the open
/// problem. Each problem keeps its own workspace, so code survives switching between problems.
/// <para>
/// Two problem sets: the practice bank (Home mode, FR-S-25) and, after joining, the live session's activity
/// (FR-S-05). A session's progress and autosaved code live in their own folder, so they never mix with practice.
/// </para>
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private sealed record ProblemSet(string Title, ProblemListViewModel List, ProgressStore Progress, CodeDraftStore Drafts)
    {
        public Dictionary<int, WorkspaceViewModel> Workspaces { get; } = [];
        public WorkspaceViewModel? LastOpen { get; set; }
    }

    private readonly JudgeEngine _engine;
    private readonly ThemeService _theme;
    private readonly MentorRouter _mentor;
    private readonly ProblemSet _practice;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private ProblemSet _current;
    private DateTimeOffset? _endsAt;
    private TimeSpan? _pausedLeft;
    private ShieldStore? _shields;
    private ShieldTrigger _shieldTrigger = ShieldTrigger.Off;
    private int? _idleShieldSeconds;
    private DateTime _lastInput = DateTime.UtcNow;
    private readonly DispatcherTimer _idle = new() { Interval = TimeSpan.FromSeconds(1) };
    private SessionPolicies? _policies;
    private readonly DispatcherTimer _liveCode = new() { Interval = LiveCodeDelay };

    // Live session: points per problem, the Hub's standings, and verdicts received (for workspaces opened later).
    private readonly Dictionary<int, decimal> _sessionPoints = [];
    private readonly Dictionary<int, ProblemStanding> _standings = [];
    private readonly Dictionary<int, List<VerdictReport>> _verdicts = [];

    /// <summary>FR-S-18–20: returned work (Home mode only).</summary>
    public MyWorkViewModel MyWork { get; }

    public ShellViewModel(JudgeEngine engine, ThemeService theme, MentorRouter mentor, ProgressStore progress,
        CodeDraftStore drafts, ProblemListViewModel problems, AboutViewModel about, AccountViewModel account, ProblemModel firstProblem)
    {
        _engine = engine;
        _theme = theme;
        _mentor = mentor;
        _practice = _current = new ProblemSet("Practice problem bank", problems, progress, drafts);
        Problems = problems;
        About = about;
        Account = account;
        MyWork = new MyWorkViewModel(account, theme);
        _theme.ThemeChanged += _ =>
        {
            OnPropertyChanged(nameof(ThemeIcon));
            OnPropertyChanged(nameof(ThemeToolTip));
        };
        About.UpdateFound += manifest =>
        {
            UpdateBannerText = $"HASA Student {manifest.Version} is available. You have {UpdateService.CurrentVersionText}.";
            IsUpdateBannerVisible = true;
        };
        About.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AboutViewModel.IsUpdateAvailable) && !About.IsUpdateAvailable) IsUpdateBannerVisible = false;
        };

        Account.SessionJoined += EnterSession;
        Account.SessionLeft += LeaveSession;
        Account.Locked += message =>
        {
            LockMessage = string.IsNullOrWhiteSpace(message) ? EyesOnTeacher : message;
            IsLocked = true;
        };
        Account.Unlocked += () => IsLocked = false;
        Account.BroadcastReceived += (message, severity) =>
        {
            BroadcastMessage = message;
            BroadcastSeverity = severity;
        };
        Account.VerdictReady += OnVerdict;
        Account.SessionRejoined += joined => _ = ApplyStandingsAsync(joined.Standings);
        Account.TimerUpdated += ApplyTimer;
        Account.CollectFinalCode = CollectFinalCode;
        Account.ForceSubmitRequested += reason =>
        {
            BroadcastMessage = reason;
            BroadcastSeverity = BroadcastSeverity.Warning;
        };
        Account.FinalSubmitted += (receipts, error) =>
        {
            if (error is not null)
            {
                BroadcastMessage = error;
                BroadcastSeverity = BroadcastSeverity.Urgent;
                return;
            }
            foreach (var receipt in receipts)
            {
                if (_current.Workspaces.TryGetValue(receipt.ProblemId, out var workspace)) workspace.FinalSubmitted(receipt);
                if (_shieldTrigger == ShieldTrigger.OnSubmit) ShieldProblem(receipt.ProblemId, "submitted", null);
            }
        };
        Account.RevealProblem += Reveal;
        _idle.Tick += (_, _) =>
        {
            if (IsInSession && _idleShieldSeconds is { } seconds && TemporaryShield is null && !IsLocked
                && DateTime.UtcNow - _lastInput > TimeSpan.FromSeconds(seconds))
                TemporaryShield = "idle";
        };
        _liveCode.Tick += (_, _) =>
        {
            _liveCode.Stop();
            SendLiveCode();
        };
        _clock.Tick += (_, _) => UpdateRemaining();

        Workspace = WorkspaceFor(firstProblem);
    }

    /// <summary>§10.3: the lock screen's text when the teacher doesn't type one.</summary>
    public const string EyesOnTeacher = "Eyes on the teacher 👀";

    public AboutViewModel About { get; }
    public AccountViewModel Account { get; }

    /// <summary>FR-S-03 / §9: the session's lockdown (null in tests that don't need it).</summary>
    public LockdownViewModel? Lockdown { get; init; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ListTitle))]
    public partial ProblemListViewModel Problems { get; set; }

    public string ListTitle => _current.Title;

    [ObservableProperty] public partial WorkspaceViewModel Workspace { get; set; }
    [ObservableProperty] public partial bool IsProblemListOpen { get; set; }

    /// <summary>Shown in a banner, e.g. when a toolchain fails its integrity check.</summary>
    [ObservableProperty] public partial string? Warning { get; set; }

    [ObservableProperty] public partial bool IsUpdateBannerVisible { get; set; }
    [ObservableProperty] public partial string UpdateBannerText { get; set; } = "";

    // ── Live session ───────────────────────────────────────────────────────────────
    [ObservableProperty] public partial bool IsInSession { get; set; }
    [ObservableProperty] public partial string SessionLabel { get; set; } = "";
    [ObservableProperty] public partial string? RemainingText { get; set; }

    /// <summary>After a session ends: the teacher's summary (FR-S-15).</summary>
    [ObservableProperty] public partial string? SessionNotice { get; set; }

    [ObservableProperty] public partial string? BroadcastMessage { get; set; }
    [ObservableProperty] public partial BroadcastSeverity BroadcastSeverity { get; set; }

    [ObservableProperty] public partial bool IsLocked { get; set; }
    [ObservableProperty] public partial string LockMessage { get; set; } = "";

    /// <summary>Segoe MDL2 glyph for the theme button: a sun in dark mode (go light), a moon in light mode.</summary>
    public string ThemeIcon => _theme.IsDark ? "" : "";
    public string ThemeToolTip => _theme.IsDark ? "Switch to light mode" : "Switch to dark mode";

    [RelayCommand]
    private void ToggleTheme() => _theme.Toggle();

    [RelayCommand]
    private void ToggleProblemList() => IsProblemListOpen = !IsProblemListOpen;

    [RelayCommand]
    private void OpenProblem(ProblemRowViewModel? row)
    {
        if (row is null) return;
        Workspace = WorkspaceFor(row.Problem);
        IsProblemListOpen = false;
    }

    [RelayCommand]
    private void DismissUpdateBanner() => IsUpdateBannerVisible = false;

    [RelayCommand]
    private void ShowUpdateDetails()
    {
        IsUpdateBannerVisible = false;
        About.IsOpen = true;
    }

    [RelayCommand]
    private void DismissBroadcast() => BroadcastMessage = null;

    [RelayCommand]
    private void DismissSessionNotice() => SessionNotice = null;

    /// <summary>
    /// FR-S-04/05: show the activity's problems. Full-screen lockdown on all monitors (FR-S-03) is HASA Guard's job
    /// (roadmap Phase 7); until then the session runs in the normal window.
    /// </summary>
    public void EnterSession(JoinSessionResult joined)
    {
        var problems = joined.Problems
            .Where(p => p.Languages.Count > 0)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.ProblemId)
            .Select((p, i) => SessionProblems.FromSession(p, i + 1))
            .ToList();
        var session = joined.Session;
        SessionLabel = $"{session.ActivityTitle} · {session.SectionCode}";
        SessionNotice = null;
        IsInSession = true;
        About.IsSessionRunning = true;

        _policies = session.Policies;
        _ = Lockdown?.EnterAsync(session.Policies);
        _endsAt = session is { StartedAt: { } started, DurationMinutes: { } minutes } ? started.AddMinutes(minutes) : null;
        _pausedLeft = null;
        if (session.Timer is { } timer) ApplyTimer(timer);
        UpdateRemaining();
        _clock.Start();
        if (joined.Lock is { } screenLock)
        {
            LockMessage = string.IsNullOrWhiteSpace(screenLock.Message) ? EyesOnTeacher : screenLock.Message;
            IsLocked = true;
        }

        if (problems.Count == 0)
        {
            SessionNotice = "This activity has no problems yet. Wait for your instructor.";
            return;
        }

        Workspace?.SaveDrafts();
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "sessions",
            session.LabSessionId.ToString());
        var progress = new ProgressStore(Path.Combine(folder, "progress.json"));
        _sessionPoints.Clear();
        _standings.Clear();
        _verdicts.Clear();
        _shields = new ShieldStore(Path.Combine(folder, "shield.json"));
        _shieldTrigger = session.Policies.ShieldTrigger;
        _idleShieldSeconds = session.Policies.IdleShieldSeconds is > 0 and var idle ? idle : null;
        TemporaryShield = null;
        _lastInput = DateTime.UtcNow;
        _idle.Start();
        foreach (var p in joined.Problems) _sessionPoints[p.ProblemId] = p.Points;
        _current = new ProblemSet(session.ActivityTitle, new ProblemListViewModel(problems, null, progress, "Activity"), progress,
            new CodeDraftStore(Path.Combine(folder, "drafts")));
        Problems = _current.List;
        _ = ApplyStandingsAsync(joined.Standings);
        Workspace = WorkspaceFor(problems[0]);
        IsProblemListOpen = true;
    }

    /// <summary>
    /// The Hub's record of this student's submissions (on join and after a reconnect): status badges, best score,
    /// and the verdicts of submissions judged while this PC was away.
    /// </summary>
    private async Task ApplyStandingsAsync(IReadOnlyList<ProblemStanding>? standings)
    {
        if (standings is null || _current == _practice) return;
        var set = _current;
        foreach (var standing in standings)
        {
            _standings[standing.ProblemId] = standing;
            if (standing.Attempts > 0) set.Progress.RecordRun(standing.ProblemId, standing.Solved);
            // §10.2: a problem solved (or submitted) before a restart is shielded again.
            if (_shieldTrigger == ShieldTrigger.OnAccepted && standing.Solved)
                ShieldProblem(standing.ProblemId, "solved", $"{standing.BestScore:0.##} / {_sessionPoints.GetValueOrDefault(standing.ProblemId):0.##}");
            else if (_shieldTrigger == ShieldTrigger.OnSubmit && standing.Attempts > 0)
                ShieldProblem(standing.ProblemId, "submitted", null);
            if (set.Workspaces.TryGetValue(standing.ProblemId, out var workspace)) workspace.ApplyStanding(standing);
        }
        foreach (var standing in standings.Where(s => s.PendingSubmissionId is not null))
        {
            try
            {
                if (await Account.GetSubmissionAsync(standing.PendingSubmissionId!.Value) is { } report && _current == set) OnVerdict(report);
            }
            catch (HubClientException)
            {
                // Still offline; VerdictReady or the next rejoin brings it.
            }
        }
    }

    private void OnVerdict(VerdictReport report)
    {
        if (_current == _practice) return;
        if (!_verdicts.TryGetValue(report.ProblemId, out var list)) _verdicts[report.ProblemId] = list = [];
        if (list.Any(r => r.SubmissionId == report.SubmissionId)) return;
        list.Add(report);
        if (report.Verdict != Verdict.SystemError) _current.Progress.RecordRun(report.ProblemId, report.Verdict == Verdict.Accepted);
        if (_shieldTrigger == ShieldTrigger.OnAccepted && report.Verdict == Verdict.Accepted)
            ShieldProblem(report.ProblemId, "solved", $"{report.Score:0.##} / {report.Points:0.##}");
        if (_current.Workspaces.TryGetValue(report.ProblemId, out var workspace)) workspace.ShowVerdict(report);
    }

    /// <summary>FR-S-15: the session ended (or this PC was signed out); back to practice, with the summary.</summary>
    public void LeaveSession(string summary)
    {
        _clock.Stop();
        _liveCode.Stop();
        _ = Lockdown?.LeaveAsync();
        _idle.Stop();
        TemporaryShield = null;
        _shields = null;
        _shieldTrigger = ShieldTrigger.Off;
        _idleShieldSeconds = null;
        _endsAt = null;
        _pausedLeft = null;
        _policies = null;
        RemainingText = null;
        IsLocked = false;
        BroadcastMessage = null;
        if (!IsInSession) return;
        IsInSession = false;
        About.IsSessionRunning = false;
        SessionNotice = string.IsNullOrWhiteSpace(summary) ? "The session has ended." : $"The session has ended. {summary}";

        if (_current == _practice) return;
        Workspace?.SaveDrafts();
        _current = _practice;
        Problems = _practice.List;
        Workspace = _practice.LastOpen ?? WorkspaceFor(_practice.List.View.Cast<ProblemRowViewModel>().First().Problem);
    }

    /// <summary>FR-T-16: the Hub keeps the time; a pause freezes the countdown, an extension moves the end.</summary>
    private void ApplyTimer(SessionTimer timer)
    {
        if (timer.RemainingSeconds is not { } seconds)
        {
            _endsAt = null;
            _pausedLeft = null;
            RemainingText = timer.Paused ? "Paused" : null;
            return;
        }
        _pausedLeft = timer.Paused ? TimeSpan.FromSeconds(seconds) : null;
        _endsAt = timer.Paused ? null : DateTimeOffset.UtcNow.AddSeconds(seconds);
        UpdateRemaining();
    }

    private static string Format(TimeSpan left) =>
        left.TotalHours >= 1 ? $"{(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}" : $"{left.Minutes}:{left.Seconds:00}";

    private void UpdateRemaining()
    {
        if (_pausedLeft is { } frozen)
        {
            RemainingText = $"Paused · {Format(frozen)} left";
            return;
        }
        if (_endsAt is not { } ends)
        {
            RemainingText = null;
            return;
        }
        var left = ends - DateTimeOffset.UtcNow;
        RemainingText = left <= TimeSpan.Zero ? "Time is up" : $"{Format(left)} left";
    }

    // ── Privacy Shield (§10) ─────────────────────────────────────────────────────────────

    /// <summary>"idle" or "manual" while the code is hidden for a moment (§10.1 add-ons); null otherwise.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsTemporarilyShielded), nameof(TemporaryShieldText))]
    public partial string? TemporaryShield { get; set; }

    public bool IsTemporarilyShielded => TemporaryShield is not null;

    public string TemporaryShieldText => TemporaryShield == "idle"
        ? "Hidden because nobody typed for a while."
        : "Hidden while you're away (F12).";

    partial void OnTemporaryShieldChanged(string? value)
    {
        Workspace.IsTemporarilyHidden = value is not null;
        if (value is null) _lastInput = DateTime.UtcNow;
    }

    /// <summary>Keyboard and mouse activity, for the idle shield.</summary>
    public void NoteInput()
    {
        if (TemporaryShield is null) _lastInput = DateTime.UtcNow;
    }

    /// <summary>F12 before leaving the seat (§10.1 Manual). In a session only.</summary>
    [RelayCommand]
    private void ShieldNow()
    {
        if (IsInSession && _current != _practice) TemporaryShield = "manual";
    }

    /// <summary>After a 1-second hold on the reveal button (the view times the hold).</summary>
    [RelayCommand]
    private void RevealTemporary() => TemporaryShield = null;

    /// <summary>The solved card's "Next problem →": the next problem in the list that isn't shielded.</summary>
    [RelayCommand]
    private void NextProblem()
    {
        var rows = _current.List.View.Cast<ProblemRowViewModel>().ToList();
        var at = rows.FindIndex(r => r.Problem.Id == Workspace.Problem.Id);
        var next = rows.Skip(at + 1).Concat(rows.Take(Math.Max(at, 0)))
            .FirstOrDefault(r => _shields?.Shielded.ContainsKey(r.Problem.Id) != true);
        if (next is not null) OpenProblem(next);
        else IsProblemListOpen = true;
    }

    private void ShieldProblem(int problemId, string reason, string? score)
    {
        if (_shields is null || _current == _practice || !_shields.Shield(problemId, reason)) return;
        if (_current.Workspaces.TryGetValue(problemId, out var workspace) && !workspace.IsSolvedShield) workspace.Shield(reason, score);
    }

    /// <summary>The teacher lifted the shield (§10.2): one problem, or all of them and any idle/F12 shield.</summary>
    private void Reveal(int? problemId)
    {
        if (_shields is null) return;
        var ids = problemId is { } id ? [id] : _shields.Shielded.Keys.ToList();
        foreach (var each in ids)
        {
            _shields.Reveal(each);
            if (_current.Workspaces.TryGetValue(each, out var workspace)) workspace.Unshield();
        }
        if (problemId is null) TemporaryShield = null;
    }

    /// <summary>Autosave for every open problem (FR-S-11).</summary>
    public void SaveAllDrafts()
    {
        foreach (var workspace in _practice.Workspaces.Values) workspace.SaveDrafts();
        if (_current != _practice)
            foreach (var workspace in _current.Workspaces.Values) workspace.SaveDrafts();
    }

    partial void OnWorkspaceChanging(WorkspaceViewModel value) => Workspace?.SaveDrafts();

    partial void OnWorkspaceChanged(WorkspaceViewModel oldValue, WorkspaceViewModel newValue)   // oldValue is null the first time (checked below)
    {
        if (oldValue is not null) oldValue.IsTemporarilyHidden = false;
        newValue.IsTemporarilyHidden = TemporaryShield is not null;
        var value = newValue;
        if (_current.Workspaces.ContainsValue(value)) _current.LastOpen = value;
        if (IsInSession && _current != _practice) SendLiveCode();   // the teacher sees which problem is open at once
    }

    // ── Live view and final code (FR-T-12, FR-S-14) ─────────────────────────────────────

    /// <summary>Code is sent to the teacher 1.5 s after the student stops typing.</summary>
    public static readonly TimeSpan LiveCodeDelay = TimeSpan.FromSeconds(1.5);

    private void OnCodeEdited(WorkspaceViewModel workspace)
    {
        if (!IsInSession || _current == _practice || workspace != Workspace) return;
        _liveCode.Stop();
        _liveCode.Start();
    }

    private void SendLiveCode()
    {
        if (IsInSession && _current != _practice && Workspace is { } workspace && _current.Workspaces.ContainsValue(workspace))
            _ = Account.SendCodeAsync(workspace.CurrentCode());
    }

    /// <summary>
    /// The Hub asked for the last code (time up, the teacher forced it, or the session is ending): every activity
    /// problem the student wrote something for, from the open editor or the saved draft. The Hub skips code it already has.
    /// </summary>
    private IReadOnlyList<SubmitRequest> CollectFinalCode()
    {
        if (!IsInSession || _current == _practice) return [];
        var requests = new List<SubmitRequest>();
        foreach (var row in _current.List.View.Cast<ProblemRowViewModel>().ToList())
        {
            var request = _current.Workspaces.TryGetValue(row.Problem.Id, out var workspace)
                ? workspace.FinalSubmission()
                : WorkspaceViewModel.FinalSubmissionFromDraft(row.Problem, _current.Drafts);
            if (request is not null) requests.Add(request);
        }
        foreach (var workspace in _current.Workspaces.Values) workspace.SaveDrafts();
        return requests;
    }

    private WorkspaceViewModel WorkspaceFor(ProblemModel problem)
    {
        if (!_current.Workspaces.TryGetValue(problem.Id, out var workspace))
        {
            var inSession = _current != _practice;
            workspace = new WorkspaceViewModel(_engine, _theme, problem, _mentor, _current.Progress, _current.Drafts,
                isGradedSession: inSession,
                submit: inSession ? Account.SubmitAsync : null,
                points: inSession ? _sessionPoints.GetValueOrDefault(problem.Id) : 0);
            _current.Workspaces[problem.Id] = workspace;
            if (inSession)
            {
                var ws = workspace;
                ws.BlockExternalPaste = _policies is { AllowExternalPaste: false };
                if (_shields?.Shielded.TryGetValue(problem.Id, out var reason) == true)
                    ws.Shield(reason, reason == "solved" && _standings.TryGetValue(problem.Id, out var best)
                        ? $"{best.BestScore:0.##} / {_sessionPoints.GetValueOrDefault(problem.Id):0.##}" : null);
                ws.Submitted += receipt =>
                {
                    if (_shieldTrigger == ShieldTrigger.OnSubmit) ShieldProblem(receipt.ProblemId, "submitted", null);
                };
                ws.RunFinished += run =>
                {
                    if (_shieldTrigger == ShieldTrigger.OnSuccessfulRun && run.Total > 0 && run.Passed == run.Total)
                        ShieldProblem(run.ProblemId, "samples", $"{run.Passed} / {run.Total} samples");
                };
                ws.CodeEdited += () => OnCodeEdited(ws);
                ws.RunFinished += run => { if (IsInSession) _ = Account.SendRunAsync(run); };
                if (_standings.TryGetValue(problem.Id, out var standing)) workspace.ApplyStanding(standing);
                foreach (var report in _verdicts.GetValueOrDefault(problem.Id) ?? []) workspace.ShowVerdict(report);
            }
        }
        return workspace;
    }
}
