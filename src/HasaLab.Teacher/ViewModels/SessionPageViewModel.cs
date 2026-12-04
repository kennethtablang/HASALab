using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Protocol;
using HasaLab.Teacher.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A line of the live results feed.</summary>
public sealed record FeedItem(string Time, string Student, string Problem, string Verdict, string Score, bool Passed, bool IsViolation = false);

public static class VerdictText
{
    public static string Of(Verdict v) => v switch
    {
        Verdict.Accepted => "Accepted",
        Verdict.WrongAnswer => "Wrong Answer",
        Verdict.CompileError => "Compile Error",
        Verdict.RuntimeError => "Runtime Error",
        Verdict.TimeLimitExceeded => "Time Limit",
        Verdict.MemoryLimitExceeded => "Memory Limit",
        Verdict.OutputLimitExceeded => "Output Limit",
        Verdict.BlankRuleFailed => "Blank Rule Failed",
        Verdict.Pending => "Judging",
        _ => "System Error",
    };
}

/// <summary>
/// Session control (FR-T-09–17): start a session, show the PIN, watch every student on the seat map (arranged like the
/// lab), open one student's live code, watch several on the Focus Wall, lock/unlock, message, collect code, pause or
/// extend the timer, and end. Follows the Hub's in-process events (§15.3).
/// </summary>
public sealed partial class SessionPageViewModel : PageViewModel, IDisposable
{
    private readonly ConsoleHost _host;
    private readonly TeacherContext _teacher;
    private readonly ThemeService _theme;
    private readonly DispatcherTimer _liveFlush;
    private readonly HashSet<int> _dirtySeats = [];
    private SeatLayout _layout = SeatLayout.Empty;
    private SeatLayout? _layoutBeforeArranging;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _clock;
    private readonly DispatcherTimer _refresh;
    private IReadOnlyList<GradebookProblem> _problems = [];
    private bool _subscribed;

    public SessionPageViewModel(ConsoleHost host, TeacherContext teacher, Dispatcher dispatcher, ThemeService theme)
    {
        _host = host;
        _teacher = teacher;
        _theme = theme;
        _theme.ThemeChanged += _ =>
        {
            Student?.SetTheme(_theme.IsDark);
            foreach (var pane in WallPanes) pane.SetTheme(_theme.IsDark);
        };
        // Code arrives every 1.5 s per typing student; the open views are refreshed at most twice a second (NFR-03 ≤ 3 s).
        _liveFlush = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(500) };
        _liveFlush.Tick += async (_, _) =>
        {
            _liveFlush.Stop();
            await FlushLiveAsync();
        };
        _dispatcher = dispatcher;
        _clock = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) =>
        {
            UpdateClock();
            Student?.Tick();
            foreach (var pane in WallPanes) pane.Tick();
        }, dispatcher);
        // Events arrive in bursts (a class joining at once); one refresh per burst.
        _refresh = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = TimeSpan.FromMilliseconds(400) };
        _refresh.Tick += async (_, _) =>
        {
            _refresh.Stop();
            await RefreshAsync();
        };
    }

    /// <summary>The Console window opens the big PIN view (projector, FR-T-09).</summary>
    public event Action<string, string, string>? ShowPinRequested;   // title, code, subtitle

    public ObservableCollection<SectionSummary> Sections { get; } = [];
    public ObservableCollection<ActivitySummary> Activities { get; } = [];
    public ObservableCollection<SeatTileViewModel> Seats { get; } = [];
    public ObservableCollection<FeedItem> Feed { get; } = [];

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial SectionSummary? SelectedSection { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial ActivitySummary? SelectedActivity { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsLive), nameof(IsPaused), nameof(IsTimed))]
    public partial SessionSummary? Live { get; set; }

    public bool IsLive => Live is not null;
    public bool IsPaused => Live?.IsPaused == true;
    public bool IsTimed => Live?.DurationMinutes is not null;

    [ObservableProperty] public partial string TimerText { get; set; } = "";
    [ObservableProperty] public partial bool TimeIsUp { get; set; }
    [ObservableProperty] public partial string CountsText { get; set; } = "";
    [ObservableProperty] public partial string HubAddress { get; set; } = "";
    [ObservableProperty] public partial string? Message { get; set; }
    [ObservableProperty] public partial BroadcastSeverity Severity { get; set; } = BroadcastSeverity.Info;
    [ObservableProperty] public partial bool IsLocked { get; set; }
    [ObservableProperty] public partial bool IsConfirmingEnd { get; set; }
    [ObservableProperty] public partial bool IsConfirmingCollect { get; set; }
    [ObservableProperty] public partial bool IsConfirmingRelease { get; set; }

    /// <summary>§9.3 fail-safe 3: the current offline unlock code, for a student PC that can't reach HASA Hub.</summary>
    [ObservableProperty] public partial string UnlockCodeText { get; set; } = "";

    /// <summary>
    /// The code is hidden unless the teacher asks for it (this screen may be on the projector, and the code lifts a
    /// student's own lockdown). It hides itself again after a minute.
    /// </summary>
    [ObservableProperty] public partial bool IsUnlockCodeShown { get; set; }
    private DateTime _unlockShownUntil;

    [RelayCommand]
    private void ToggleUnlockCode()
    {
        IsUnlockCodeShown = !IsUnlockCodeShown;
        _unlockShownUntil = DateTime.UtcNow.AddMinutes(1);
        UpdateUnlockCode();
    }
    [ObservableProperty] public partial string UnlockCodeExpires { get; set; } = "";

    /// <summary>The lab secret, shown on request, for installing HASA Student (<c>LABSECRET=</c>).</summary>
    [ObservableProperty] public partial string? LabSecretText { get; set; }

    private HasaLab.Hub.Security.LabSecretStore? _labSecret;

    public IReadOnlyList<BroadcastSeverity> Severities { get; } = [BroadcastSeverity.Info, BroadcastSeverity.Warning, BroadcastSeverity.Urgent];

    public async Task LoadAsync()
    {
        HubAddress = _host.HubAddressText;
        if (_labSecret is null && _host.IsHubRunning)
        {
            var store = _host.Services.GetRequiredService<HasaLab.Hub.Security.LabSecretStore>();
            await Task.Run(() => store.Secret);   // first use reads (or makes) it in the database
            _labSecret = store;
            if (store.WasReplaced)
                Notice = "The lab secret couldn't be read, so a new one was made. Give student PCs the new lab secret (Show lab secret).";
        }
        UpdateUnlockCode();
        _clock.Start();
        await RunAsync(async () =>
        {
            var sections = await _host.RunAsync<ClassroomService, List<SectionSummary>>(c => c.ListSectionsAsync(_teacher.TeacherId));
            var activities = await _host.RunAsync<ActivityService, List<ActivitySummary>>(a => a.ListAsync(_teacher.TeacherId));
            Replace(Sections, sections);
            Replace(Activities, activities.Where(a => a.ProblemCount > 0));
            SelectedSection = Sections.FirstOrDefault(s => s.SectionId == SelectedSection?.SectionId) ?? Sections.FirstOrDefault();
            SelectedActivity = Activities.FirstOrDefault(a => a.ActivityId == SelectedActivity?.ActivityId) ?? Activities.FirstOrDefault();
            Live = await _host.RunAsync<GradebookService, SessionSummary?>(g => g.CurrentSessionAsync(_teacher.TeacherId));
            _layout = await _host.RunAsync<MonitorService, SeatLayout>(m => m.GetSeatLayoutAsync());
        });
        if (Live is not null)
        {
            Subscribe();
            await RefreshAsync();
            _clock.Start();
        }
    }

    private bool CanStart() => SelectedSection is not null && SelectedActivity is not null && !IsLive;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        if (SelectedSection is not { } section || SelectedActivity is not { } activity) return;
        await RunAsync(async () =>
        {
            var started = await _host.RunAsync<SessionService, LabSession>(s => s.StartAsync(_teacher.TeacherId, activity.ActivityId, section.SectionId));
            Live = await _host.RunAsync<GradebookService, SessionSummary>(g => g.GetSessionAsync(_teacher.TeacherId, started.LabSessionId));
            Feed.Clear();
            IsLocked = false;
            CloseStudent();
            WallPanes.Clear();
            foreach (var tile in Seats) tile.IsPinned = false;
            Subscribe();
            await RefreshAsync();
            _clock.Start();
            Notice = $"Session started. Students join with PIN {started.SessionPin}.";
        });
        StartCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void ShowPin()
    {
        if (Live is { } live) ShowPinRequested?.Invoke($"{live.ActivityTitle} · {live.SectionCode}", live.SessionPin, $"Open HASA Student, sign in, and enter this Session PIN.   HASA Hub: {HubAddress}");
    }

    [RelayCommand]
    private async Task LockAsync()
    {
        if (Live is not { } live) return;
        if (await RunAsync(() => _host.RunAsync<SessionService>(s => s.LockScreensAsync(_teacher.TeacherId, live.LabSessionId, Message is { Length: > 0 } m ? m.Trim() : null)), busy: false))
        {
            IsLocked = true;
            Notice = "Screens locked.";
        }
    }

    [RelayCommand]
    private async Task UnlockAsync()
    {
        if (Live is not { } live) return;
        if (await RunAsync(() => _host.RunAsync<SessionService>(s => s.UnlockScreensAsync(_teacher.TeacherId, live.LabSessionId)), busy: false))
        {
            IsLocked = false;
            Notice = "Screens unlocked.";
        }
    }

    [RelayCommand]
    private async Task SendMessageAsync()
    {
        if (Live is not { } live) return;
        var text = (Message ?? "").Trim();
        if (text.Length == 0)
        {
            Error = "Type a message first.";
            return;
        }
        if (text.Length > 500) text = text[..500];
        if (await RunAsync(() => _host.RunAsync<SessionService>(s => s.BroadcastAsync(_teacher.TeacherId, live.LabSessionId, text, Severity)), busy: false))
        {
            Notice = $"Message sent to everyone: “{text}”";
            Message = null;
        }
    }

    [RelayCommand] private void AskEnd() => IsConfirmingEnd = true;
    [RelayCommand] private void CancelEnd() => IsConfirmingEnd = false;

    [RelayCommand]
    private async Task ConfirmEndAsync()
    {
        IsConfirmingEnd = false;
        if (Live is not { } live) return;
        if (await RunAsync(() => _host.RunAsync<SessionService>(s => s.EndAsync(_teacher.TeacherId, live.LabSessionId,
                $"{live.ActivityTitle} has ended. Your submissions are saved."))))
        {
            Unsubscribe();   // the clock keeps running: it also shows the offline unlock code
            Live = null;
            CloseStudent();
            WallPanes.Clear();
            IsArranging = false;
            Seats.Clear();
            RebuildSeatMap();
            IsLocked = false;
            TimerText = CountsText = "";
            Notice = $"Session ended. Its results are under Results.";
            StartCommand.NotifyCanExecuteChanged();
            SessionEnded?.Invoke();
        }
    }

    /// <summary>The shell refreshes Results after a session ends.</summary>
    public event Action? SessionEnded;

    [RelayCommand]
    private Task RefreshNowAsync() => RefreshAsync();

    private async Task RefreshAsync()
    {
        if (Live is not { } live) return;
        await RunAsync(async () =>
        {
            var snapshot = await _host.RunAsync<MonitorService, SessionMonitorSnapshot>(m => m.SnapshotAsync(_teacher.TeacherId, live.LabSessionId));
            _problems = snapshot.Problems;
            Live = snapshot.Session;
            // Update tiles in place (no flicker); add and remove as the class list changes.
            var byId = Seats.ToDictionary(s => s.StudentId);
            var ordered = new List<SeatTileViewModel>();
            foreach (var seat in snapshot.Seats)
            {
                if (!byId.TryGetValue(seat.StudentId, out var tile)) tile = new SeatTileViewModel(seat.StudentId);
                tile.Update(seat, snapshot.Problems);
                ordered.Add(tile);
            }
            if (!ordered.SequenceEqual(Seats)) Replace(Seats, ordered);
            RebuildSeatMap();
            RebuildWall();
            if (Student is { } open) _dirtySeats.Add(open.SessionStudentId);
            ScheduleLiveFlush();
            var online = snapshot.Seats.Count(s => s.State == SeatState.Online);
            var joined = snapshot.Seats.Count(s => s.State != SeatState.NotJoined);
            CountsText = $"{online} online · {joined} joined · {snapshot.Seats.Count} in {live.SectionCode}";
            UpdateClock();
        }, busy: false);
    }

    private void UpdateUnlockCode()
    {
        if (_labSecret is null) return;
        if (IsUnlockCodeShown && DateTime.UtcNow > _unlockShownUntil) IsUnlockCodeShown = false;
        var (code, validFor) = _labSecret.Current(DateTimeOffset.UtcNow);
        UnlockCodeText = IsUnlockCodeShown ? HasaLab.Core.Security.UnlockCode.Format(code) : "•••• ••••";
        UnlockCodeExpires = $"changes in {(int)validFor.TotalMinutes}:{validFor.Seconds:00}";
    }

    [RelayCommand]
    private void ToggleLabSecret() => LabSecretText = LabSecretText is null ? _labSecret?.Text : null;

    [RelayCommand] private void AskRelease() => IsConfirmingRelease = true;
    [RelayCommand] private void CancelRelease() => IsConfirmingRelease = false;

    /// <summary>FR-T-18 Emergency Release All: every connected PC drops its lockdown now, whatever state the session is in.</summary>
    [RelayCommand]
    private async Task ConfirmReleaseAsync()
    {
        IsConfirmingRelease = false;
        var count = 0;
        if (await RunAsync(async () => count = await _host.RunAsync<SessionService, int>(s => s.EmergencyReleaseAllAsync(_teacher.TeacherId)), busy: false))
            Notice = count == 0
                ? "No student PC is connected. PCs that can't reach HASA Hub release themselves after 3 minutes, or with the unlock code."
                : $"Lockdown released on {count} connected PC{(count == 1 ? "" : "s")}. Sessions go on without it.";
        await RefreshAsync();
    }

    private void UpdateClock()
    {
        UpdateUnlockCode();
        if (Live is not { StartedAt: not null } live)
        {
            TimerText = "";
            return;
        }
        var now = DateTime.UtcNow;
        var paused = live.IsPaused ? "Paused · " : "";
        if (live.Remaining(now) is { } left)
        {
            TimeIsUp = left <= TimeSpan.Zero;
            var extra = live.ExtraMinutes > 0 ? $" (+{live.ExtraMinutes} min)" : "";
            TimerText = TimeIsUp ? "Time is up · last code collected" : $"{paused}{(int)left.TotalMinutes}:{left.Seconds:00} left{extra}";
        }
        else
        {
            TimeIsUp = false;
            var elapsed = live.Elapsed(now);
            TimerText = $"{paused}{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00} elapsed · no time limit";
        }
    }

    // ── Timer and collecting code (FR-T-16, FR-T-14, FR-S-14) ─────────────────────────

    [RelayCommand]
    private async Task PauseAsync()
    {
        if (Live is not { } live) return;
        if (await RunAsync(() => _host.RunAsync<SessionService, SessionTimer>(s => s.PauseAsync(_teacher.TeacherId, live.LabSessionId)), busy: false))
        {
            Notice = "Session paused: the timer has stopped and submissions wait until you resume.";
            await RefreshAsync();
        }
    }

    [RelayCommand]
    private async Task ResumeAsync()
    {
        if (Live is not { } live) return;
        if (await RunAsync(() => _host.RunAsync<SessionService, SessionTimer>(s => s.ResumeAsync(_teacher.TeacherId, live.LabSessionId)), busy: false))
        {
            Notice = "Session resumed.";
            await RefreshAsync();
        }
    }

    /// <summary>Adds minutes to the time limit (the parameter is the number of minutes, from the button).</summary>
    [RelayCommand]
    private async Task ExtendAsync(string? minutesText)
    {
        if (Live is not { } live || !int.TryParse(minutesText, out var minutes)) return;
        if (await RunAsync(() => _host.RunAsync<SessionService, SessionTimer>(s => s.ExtendAsync(_teacher.TeacherId, live.LabSessionId, minutes)), busy: false))
        {
            Notice = $"Added {minutes} minutes.";
            await RefreshAsync();
        }
    }

    [RelayCommand] private void AskCollect() => IsConfirmingCollect = true;
    [RelayCommand] private void CancelCollect() => IsConfirmingCollect = false;

    /// <summary>FR-T-14 Force submit, for everyone: each student's last code is judged (best scores are kept).</summary>
    [RelayCommand]
    private async Task ConfirmCollectAsync()
    {
        IsConfirmingCollect = false;
        if (Live is not { } live) return;
        if (await RunAsync(() => _host.RunAsync<SessionService>(s => s.ForceSubmitAsync(_teacher.TeacherId, live.LabSessionId)), busy: false))
            Notice = "Collecting everyone's code. It's judged as it arrives; best scores are kept.";
    }

    // ── Seat map (FR-T-10) ───────────────────────────────────────────────────────────

    /// <summary>The lab's grid, row by row; each cell shows whoever is at that PC now.</summary>
    public ObservableCollection<SeatCellViewModel> Cells { get; } = [];

    /// <summary>Students whose PC isn't on the map (and, while arranging, PCs to place).</summary>
    public ObservableCollection<SeatTileViewModel> Unplaced { get; } = [];

    [ObservableProperty] public partial int SeatRows { get; set; } = SeatLayout.Empty.Rows;
    [ObservableProperty] public partial int SeatColumns { get; set; } = SeatLayout.Empty.Columns;

    /// <summary>The map is shown once at least one PC is placed (or while arranging); until then, a plain list of tiles.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowList))] public partial bool ShowMap { get; set; }
    public bool ShowList => !ShowMap;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ArrangeHint))] public partial bool IsArranging { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ArrangeHint))] public partial string? PickedMachine { get; set; }

    public string ArrangeHint => PickedMachine is { } pc
        ? $"Now click the cell where {pc} sits. Click another PC to swap them."
        : "Click a student (or a placed PC), then the cell where that PC sits in the room.";

    /// <summary>0 = seat map, 1 = Focus Wall.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsWall), nameof(IsSeatView))] public partial int ViewMode { get; set; }
    public bool IsWall => ViewMode == 1;
    public bool IsSeatView => ViewMode == 0;

    [RelayCommand] private void ShowSeats() => ViewMode = 0;

    [RelayCommand]
    private void ShowWall()
    {
        IsArranging = false;
        ViewMode = 1;
        RebuildWall();
    }

    [RelayCommand]
    private void StartArranging()
    {
        ViewMode = 0;
        _layoutBeforeArranging = _layout;
        PickedMachine = null;
        IsArranging = true;
        RebuildSeatMap();
    }

    [RelayCommand]
    private async Task FinishArrangingAsync()
    {
        var layout = _layout;
        if (await RunAsync(async () => _layout = await _host.RunAsync<MonitorService, SeatLayout>(m => m.SaveSeatLayoutAsync(_teacher.TeacherId, layout)), busy: false))
        {
            IsArranging = false;
            PickedMachine = null;
            Notice = "Seat map saved for this lab.";
            RebuildSeatMap();
        }
    }

    [RelayCommand]
    private void CancelArranging()
    {
        _layout = _layoutBeforeArranging ?? _layout;
        IsArranging = false;
        PickedMachine = null;
        RebuildSeatMap();
    }

    [RelayCommand]
    private void ResizeMap(string? change)
    {
        var (rows, columns) = change switch
        {
            "row+" => (_layout.Rows + 1, _layout.Columns),
            "row-" => (_layout.Rows - 1, _layout.Columns),
            "col+" => (_layout.Rows, _layout.Columns + 1),
            "col-" => (_layout.Rows, _layout.Columns - 1),
            _ => (_layout.Rows, _layout.Columns),
        };
        rows = Math.Clamp(rows, 1, MonitorService.MaxGrid);
        columns = Math.Clamp(columns, 1, MonitorService.MaxGrid);
        // PCs outside the smaller grid go back to the unplaced list.
        var seats = _layout.Seats.Where(p => p.Value.Row <= rows && p.Value.Column <= columns).ToDictionary(StringComparer.OrdinalIgnoreCase);
        _layout = new SeatLayout(rows, columns, seats);
        RebuildSeatMap();
    }

    /// <summary>Takes the picked PC off the map.</summary>
    [RelayCommand]
    private void Unplace()
    {
        if (PickedMachine is not { } machine) return;
        var seats = _layout.Seats.Where(p => !p.Key.Equals(machine, StringComparison.OrdinalIgnoreCase)).ToDictionary(StringComparer.OrdinalIgnoreCase);
        _layout = _layout with { Seats = seats };
        PickedMachine = null;
        RebuildSeatMap();
    }

    /// <summary>A tile was clicked: pick its PC while arranging, otherwise open the student's live view.</summary>
    [RelayCommand]
    private async Task TileClickAsync(SeatTileViewModel? tile)
    {
        if (tile is null) return;
        if (IsArranging)
        {
            if (tile.Machine is not { Length: > 0 } machine)
            {
                Error = $"{tile.Name} hasn't connected from a PC yet, so there's no PC to place.";
                return;
            }
            Error = null;
            PickedMachine = PickedMachine == machine ? null : machine;
            RebuildSeatMap();
            return;
        }
        await OpenStudentAsync(tile);
    }

    /// <summary>A cell was clicked: place the picked PC there (swapping with the PC already there), or pick that cell's PC.</summary>
    [RelayCommand]
    private async Task CellClickAsync(SeatCellViewModel? cell)
    {
        if (cell is null) return;
        if (!IsArranging)
        {
            if (cell.Tile is { } tile) await OpenStudentAsync(tile);
            return;
        }
        if (PickedMachine is not { } picked)
        {
            PickedMachine = cell.Machine;
            RebuildSeatMap();
            return;
        }
        var seats = new Dictionary<string, SeatPosition>(_layout.Seats, StringComparer.OrdinalIgnoreCase);
        var from = seats.GetValueOrDefault(picked);
        if (cell.Machine is { } other && !other.Equals(picked, StringComparison.OrdinalIgnoreCase))
        {
            if (from is not null) seats[other] = from;
            else seats.Remove(other);
        }
        seats[picked] = new SeatPosition(cell.Row, cell.Column);
        _layout = _layout with { Seats = seats };
        PickedMachine = null;
        RebuildSeatMap();
    }

    private void RebuildSeatMap()
    {
        var layout = _layout;
        ShowMap = IsArranging || layout.Seats.Count > 0;
        if (SeatRows != layout.Rows || SeatColumns != layout.Columns || Cells.Count != layout.Rows * layout.Columns)
        {
            SeatRows = layout.Rows;
            SeatColumns = layout.Columns;
            Cells.Clear();
            for (var r = 1; r <= layout.Rows; r++)
                for (var c = 1; c <= layout.Columns; c++)
                    Cells.Add(new SeatCellViewModel(r, c));
        }

        // Whoever uses a PC now: an online student first, then the one seen there last.
        var byMachine = Seats.Where(t => t.Machine is { Length: > 0 } && t.State != SeatState.NotJoined)
            .GroupBy(t => t.Machine!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.State == SeatState.Online ? 0 : 1).First(), StringComparer.OrdinalIgnoreCase);
        var placed = new HashSet<SeatTileViewModel>();
        foreach (var cell in Cells)
        {
            var machine = layout.Seats.FirstOrDefault(p => p.Value.Row == cell.Row && p.Value.Column == cell.Column).Key;
            cell.Machine = machine;
            cell.Tile = machine is not null && byMachine.TryGetValue(machine, out var tile) ? tile : null;
            if (cell.Tile is not null) placed.Add(cell.Tile);
        }
        foreach (var tile in Seats) tile.IsPicked = PickedMachine is { } pc && pc.Equals(tile.Machine, StringComparison.OrdinalIgnoreCase);
        var rest = Seats.Where(t => !placed.Contains(t)).OrderBy(t => t.State == SeatState.NotJoined ? 1 : 0).ToList();
        if (!rest.SequenceEqual(Unplaced)) Replace(Unplaced, rest);
    }

    // ── Live view of one student (FR-T-12, FR-T-14) ────────────────────────────────────

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStudent), nameof(ShowFeed))]
    public partial CodePaneViewModel? Student { get; set; }

    [ObservableProperty] public partial SeatTileViewModel? StudentTile { get; set; }
    [ObservableProperty] public partial string? StudentMessage { get; set; }

    public bool HasStudent => Student is not null;
    public bool ShowFeed => Student is null;

    private async Task OpenStudentAsync(SeatTileViewModel tile)
    {
        if (tile.SessionStudentId is not { } seat)
        {
            Error = $"{tile.Name} hasn't joined this session yet.";
            return;
        }
        Error = null;
        if (StudentTile is { } previous) previous.IsSelected = false;
        tile.IsSelected = true;
        StudentTile = tile;
        StudentMessage = null;
        Student = new CodePaneViewModel(seat, _theme.IsDark) { Name = tile.Name, Machine = tile.Machine };
        _dirtySeats.Add(seat);
        await FlushLiveAsync();
    }

    [RelayCommand]
    private void CloseStudent()
    {
        if (StudentTile is { } tile) tile.IsSelected = false;
        StudentTile = null;
        Student = null;
    }

    private Task<bool> SeatActionAsync(Func<SessionService, int, int, Task> action, string done)
    {
        if (Live is not { } live || StudentTile is not { SessionStudentId: { } seat }) return Task.FromResult(false);
        return SeatActionCoreAsync();

        async Task<bool> SeatActionCoreAsync()
        {
            var ok = await RunAsync(() => _host.RunAsync<SessionService>(s => action(s, live.LabSessionId, seat)), busy: false);
            if (ok)
            {
                Notice = done;
                await RefreshAsync();
            }
            return ok;
        }
    }

    [RelayCommand]
    private Task LockStudentAsync() => SeatActionAsync((s, session, seat) =>
        s.LockScreensAsync(_teacher.TeacherId, session, StudentMessage is { Length: > 0 } m ? m.Trim() : null, seat), $"{StudentTile?.Name}'s screen is locked.");

    [RelayCommand]
    private Task UnlockStudentAsync() => SeatActionAsync((s, session, seat) => s.UnlockScreensAsync(_teacher.TeacherId, session, seat), $"{StudentTile?.Name}'s screen is unlocked.");

    [RelayCommand]
    private async Task MessageStudentAsync()
    {
        var text = (StudentMessage ?? "").Trim();
        if (text.Length == 0)
        {
            Error = "Type a message first.";
            return;
        }
        if (text.Length > 500) text = text[..500];
        if (await SeatActionAsync((s, session, seat) => s.BroadcastAsync(_teacher.TeacherId, session, text, BroadcastSeverity.Info, seat),
                $"Message sent to {StudentTile?.Name}: “{text}”"))
            StudentMessage = null;
    }

    [RelayCommand]
    private Task CollectStudentAsync() => SeatActionAsync((s, session, seat) => s.ForceSubmitAsync(_teacher.TeacherId, session, seat),
        $"Collecting {StudentTile?.Name}'s code.");

    /// <summary>§10.2: lifts the student's Privacy Shield on every problem (e.g. to go over their code together).</summary>
    [RelayCommand]
    private Task RevealStudentAsync() => SeatActionAsync((s, session, seat) => s.RevealShieldAsync(_teacher.TeacherId, session, seat),
        $"{StudentTile?.Name} can see their hidden code again.");

    [RelayCommand]
    private Task RemoveStudentAsync() => SeatActionAsync((s, session, seat) => s.RemoveStudentAsync(_teacher.TeacherId, session, seat),
        $"{StudentTile?.Name} was removed from the session. Their work so far is kept; Re-admit lets them join again.");

    [RelayCommand]
    private Task ReadmitStudentAsync() => SeatActionAsync((s, session, seat) => s.ReadmitStudentAsync(_teacher.TeacherId, session, seat),
        $"{StudentTile?.Name} can join again.");

    [RelayCommand]
    private void TogglePin()
    {
        if (StudentTile is not { } tile) return;
        tile.IsPinned = !tile.IsPinned;
        if (tile.IsPinned) _pinOrder.Add(tile);
        else _pinOrder.Remove(tile);
        RebuildWall();
    }

    // ── Focus Wall (FR-T-13) ───────────────────────────────────────────────────────────

    private readonly List<SeatTileViewModel> _pinOrder = [];

    public ObservableCollection<CodePaneViewModel> WallPanes { get; } = [];
    public IReadOnlyList<int> WallSizes { get; } = [4, 9, 16];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(WallColumns))] public partial int WallSize { get; set; } = 4;
    public int WallColumns => WallSize switch { <= 4 => 2, <= 9 => 3, _ => 4 };

    partial void OnWallSizeChanged(int value) => RebuildWall();

    /// <summary>Pinned students first, then online students in seat-map order, up to the wall's size.</summary>
    private void RebuildWall()
    {
        if (!IsWall) return;
        var order = Cells.Where(c => c.Tile is not null).Select(c => c.Tile!).Concat(Unplaced).ToList();
        var chosen = _pinOrder.Where(t => t.SessionStudentId is not null)
            .Concat(order.Where(t => !t.IsPinned && t.State == SeatState.Online && t.SessionStudentId is not null && !t.IsRemoved))
            .Distinct().Take(WallSize).ToList();
        var ids = chosen.Select(t => t.SessionStudentId!.Value).ToList();
        if (ids.SequenceEqual(WallPanes.Select(p => p.SessionStudentId))) return;
        var existing = WallPanes.ToDictionary(p => p.SessionStudentId);
        WallPanes.Clear();
        foreach (var tile in chosen)
        {
            var id = tile.SessionStudentId!.Value;
            if (!existing.TryGetValue(id, out var pane))
            {
                pane = new CodePaneViewModel(id, _theme.IsDark) { Name = tile.Name, Machine = tile.Machine };
                _dirtySeats.Add(id);
            }
            WallPanes.Add(pane);
        }
        ScheduleLiveFlush();
    }

    [RelayCommand]
    private async Task OpenPaneAsync(CodePaneViewModel? pane)
    {
        if (pane is not null && Seats.FirstOrDefault(t => t.SessionStudentId == pane.SessionStudentId) is { } tile) await OpenStudentAsync(tile);
    }

    // ── Live code refresh ───────────────────────────────────────────────────────────────

    private void ScheduleLiveFlush()
    {
        if (!_liveFlush.IsEnabled) _liveFlush.Start();
    }

    /// <summary>Fetches the code of the changed students that are on screen (live view, Focus Wall) in one call.</summary>
    private async Task FlushLiveAsync()
    {
        if (Live is not { } live || _dirtySeats.Count == 0) return;
        var visible = new Dictionary<int, List<CodePaneViewModel>>();
        void Add(CodePaneViewModel pane)
        {
            if (!visible.TryGetValue(pane.SessionStudentId, out var list)) visible[pane.SessionStudentId] = list = [];
            list.Add(pane);
        }
        if (Student is { } student) Add(student);
        if (IsWall) foreach (var pane in WallPanes) Add(pane);
        var wanted = _dirtySeats.Where(visible.ContainsKey).ToList();
        _dirtySeats.Clear();
        if (wanted.Count == 0) return;
        try
        {
            var views = await _host.RunAsync<MonitorService, IReadOnlyList<LiveCodeView>>(m => m.LiveCodeAsync(_teacher.TeacherId, live.LabSessionId, wanted));
            foreach (var view in views)
                foreach (var pane in visible.GetValueOrDefault(view.SessionStudentId) ?? [])
                    pane.Show(view, _problems);
        }
        catch (Exception e) when (e is InvalidOperationException or AccountException)
        {
            // The session ended or the Hub stopped; the next refresh shows why.
        }
    }

    // ── Hub events (raised on Hub threads) ───────────────────────────────────────────

    private void Subscribe()
    {
        if (_subscribed) return;
        var events = _host.Events;
        events.StudentJoined += OnJoined;
        events.StudentDisconnected += OnSeatChanged;
        events.ActiveProblemChanged += OnActiveProblem;
        events.SubmissionJudged += OnJudged;
        events.CodeUpdated += OnLiveChanged;
        events.RunMirrored += OnLiveChanged;
        events.ViolationRaised += OnViolation;
        events.TimerChanged += OnTimerChanged;
        events.LockdownChanged += OnSeatChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed) return;
        var events = _host.Events;
        events.StudentJoined -= OnJoined;
        events.StudentDisconnected -= OnSeatChanged;
        events.ActiveProblemChanged -= OnActiveProblem;
        events.SubmissionJudged -= OnJudged;
        events.CodeUpdated -= OnLiveChanged;
        events.RunMirrored -= OnLiveChanged;
        events.ViolationRaised -= OnViolation;
        events.TimerChanged -= OnTimerChanged;
        events.LockdownChanged -= OnSeatChanged;
        _subscribed = false;
    }

    private bool IsMine(int labSessionId) => Live?.LabSessionId == labSessionId;

    private void OnJoined(int labSessionId, SeatInfo _) => ScheduleRefresh(labSessionId);
    private void OnSeatChanged(int labSessionId, int _) => ScheduleRefresh(labSessionId);
    private void OnActiveProblem(int labSessionId, int _, int? __) => ScheduleRefresh(labSessionId);

    private void OnJudged(JudgedInfo info) => _dispatcher.BeginInvoke(() =>
    {
        if (!IsMine(info.LabSessionId)) return;
        var code = _problems.FirstOrDefault(p => p.ProblemId == info.ProblemId)?.Code;
        Feed.Insert(0, new FeedItem(DateTime.Now.ToString("h:mm:ss tt"), info.StudentName, $"{code} {info.ProblemTitle}".Trim(),
            VerdictText.Of(info.Verdict), $"{info.Score:0.##}/{info.Points:0.##}", info.Verdict == Verdict.Accepted));
        while (Feed.Count > 200) Feed.RemoveAt(Feed.Count - 1);
        _refresh.Stop();
        _refresh.Start();
    });

    private void OnLiveChanged(int labSessionId, int seatId) => _dispatcher.BeginInvoke(() =>
    {
        if (!IsMine(labSessionId)) return;
        if (Seats.FirstOrDefault(t => t.SessionStudentId == seatId) is { } tile)
        {
            var (code, run) = _host.Services.GetRequiredService<LiveSessionState>().Live(seatId);
            tile.ApplyLive(code, run);
        }
        _dirtySeats.Add(seatId);
        ScheduleLiveFlush();
    });

    private void OnViolation(ViolationInfo info) => _dispatcher.BeginInvoke(() =>
    {
        if (!IsMine(info.LabSessionId)) return;
        Feed.Insert(0, new FeedItem(info.OccurredAt.ToLocalTime().ToString("h:mm:ss tt"), info.StudentName, info.Details ?? "",
            ViolationText(info.Type), "", false, IsViolation: true));
        while (Feed.Count > 200) Feed.RemoveAt(Feed.Count - 1);
        _refresh.Stop();
        _refresh.Start();
    });

    private void OnTimerChanged(int labSessionId) => ScheduleRefresh(labSessionId);

    public static string ViolationText(ViolationType type) => type switch
    {
        ViolationType.ExternalPaste => "⚠ External paste blocked",
        ViolationType.BlockedProcess => "⚠ Blocked app",
        ViolationType.FocusLost => "⚠ Left HASA Student",
        ViolationType.ConnectionLost => "⚠ Connection lost",
        ViolationType.HookBypass => "⚠ Lockdown bypass attempt",
        _ => "⚠ HASA Guard tampering",
    };

    private void ScheduleRefresh(int labSessionId) => _dispatcher.BeginInvoke(() =>
    {
        if (!IsMine(labSessionId)) return;
        _refresh.Stop();
        _refresh.Start();
    });

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items) target.Add(item);
    }

    public void Dispose()
    {
        _clock.Stop();
        _refresh.Stop();
        _liveFlush.Stop();
        if (_host.IsHubRunning) Unsubscribe();
    }
}
