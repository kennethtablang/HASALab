using CommunityToolkit.Mvvm.ComponentModel;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Hub.Teaching;
using HasaLab.Student.Editor;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

namespace HasaLab.Teacher.ViewModels;

/// <summary>One student's tile (FR-T-11): name, PC, connection, current problem and language, progress, last verdict, violations.</summary>
public sealed partial class SeatTileViewModel(int studentId) : ObservableObject
{
    public int StudentId { get; } = studentId;
    public int? SessionStudentId { get; private set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string StudentNumber { get; set; } = "";
    [ObservableProperty] public partial SeatState State { get; set; }
    [ObservableProperty] public partial string StateText { get; set; } = "";
    [ObservableProperty] public partial string? Machine { get; set; }
    [ObservableProperty] public partial string? Working { get; set; }
    [ObservableProperty] public partial string Progress { get; set; } = "";
    [ObservableProperty] public partial string? LastVerdict { get; set; }
    [ObservableProperty] public partial bool LastPassed { get; set; }

    /// <summary>The bottom-right text is a local Run (neutral), not an official verdict.</summary>
    [ObservableProperty] public partial bool LastIsRun { get; set; }

    private Verdict? _lastVerdict;
    private IReadOnlyList<GradebookProblem> _problems = [];
    [ObservableProperty] public partial int Violations { get; set; }
    [ObservableProperty] public partial bool IsLocked { get; set; }
    [ObservableProperty] public partial bool IsRemoved { get; set; }
    [ObservableProperty] public partial string? LastRun { get; set; }

    /// <summary>Open in the live view.</summary>
    [ObservableProperty] public partial bool IsSelected { get; set; }

    /// <summary>Picked to be moved while arranging the seat map.</summary>
    [ObservableProperty] public partial bool IsPicked { get; set; }

    [ObservableProperty] public partial bool IsPinned { get; set; }

    /// <summary>§9: "locked down", "not locked down"… (empty when not in the session).</summary>
    [ObservableProperty] public partial string? LockdownText { get; set; }
    [ObservableProperty] public partial string? LockdownDetail { get; set; }

    /// <summary>Online in the session without the full lockdown: worth a look.</summary>
    [ObservableProperty] public partial bool IsUnprotected { get; set; }

    public bool HasViolations => Violations > 0;
    partial void OnViolationsChanged(int value) => OnPropertyChanged(nameof(HasViolations));

    public LanguageId? Language { get; private set; }
    public int? ActiveProblemId { get; private set; }

    /// <summary>
    /// Code or a Run just arrived (no database round trip): the tile follows the student's problem and language at once,
    /// and shows the Run until an official verdict exists.
    /// </summary>
    public void ApplyLive(HasaLab.Hub.Sessions.LiveCode? code, HasaLab.Hub.Sessions.MirroredRun? run)
    {
        if (code is not null)
        {
            Language = code.Language;
            ActiveProblemId = code.ProblemId;
            UpdateWorking();
        }
        if (run is not null)
        {
            LastRun = $"Run {run.Passed}/{run.Total}";
            if (_lastVerdict is null)
            {
                LastVerdict = LastRun;
                LastIsRun = true;
            }
        }
    }

    private void UpdateWorking()
    {
        var language = Language is { } l ? " · " + LanguageInfo.Get(l).Name : "";
        Working = State == SeatState.Online && _problems.FirstOrDefault(p => p.ProblemId == ActiveProblemId) is { } p ? $"On {p.Code} {p.Title}{language}" : null;
    }

    public void Update(SeatStatus seat, IReadOnlyList<GradebookProblem> problems)
    {
        SessionStudentId = seat.SessionStudentId;
        _problems = problems;
        _lastVerdict = seat.LastVerdict;
        Name = seat.Name;
        StudentNumber = seat.StudentNumber;
        State = seat.State;
        IsRemoved = seat.IsRemoved;
        StateText = seat.IsRemoved ? "Removed" : seat.State switch { SeatState.Online => "Online", SeatState.Offline => "Offline", _ => "Not joined" };
        Machine = seat.MachineName;
        Language = seat.Language;
        ActiveProblemId = seat.ActiveProblemId;
        UpdateWorking();
        Progress = seat.State == SeatState.NotJoined ? "" : $"{seat.Solved}/{problems.Count} solved · {seat.Score:0.##} pts";
        LastVerdict = seat.LastVerdict is { } v ? $"{VerdictText.Of(v)} · {problems.FirstOrDefault(p => p.ProblemId == seat.LastVerdictProblemId)?.Code}" : seat.LastRun;
        LastPassed = seat.LastVerdict == Verdict.Accepted;
        LastIsRun = seat.LastVerdict is null && seat.LastRun is not null;
        Violations = seat.Violations;
        IsLocked = seat.IsLocked;
        LastRun = seat.LastRun;
        var lockdown = seat.State == SeatState.Online ? seat.Lockdown : null;
        LockdownText = lockdown?.State switch
        {
            HasaLab.Protocol.LockdownState.Locked => "locked down",
            HasaLab.Protocol.LockdownState.KioskOnly => "full screen only",
            HasaLab.Protocol.LockdownState.Unprotected => "not locked down",
            HasaLab.Protocol.LockdownState.Released => "lockdown released",
            _ => null,
        };
        LockdownDetail = lockdown?.Detail;
        IsUnprotected = lockdown?.State is HasaLab.Protocol.LockdownState.Unprotected or HasaLab.Protocol.LockdownState.Released;
    }
}

/// <summary>A cell of the seat map grid (FR-T-10): a PC's place in the lab, and whoever sits there now.</summary>
public sealed partial class SeatCellViewModel(int row, int column) : ObservableObject
{
    public int Row { get; } = row;
    public int Column { get; } = column;
    public string Label => $"Row {Row}, seat {Column}";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsEmptySeat), nameof(IsFree))]
    public partial string? Machine { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsEmptySeat), nameof(IsFree))]
    public partial SeatTileViewModel? Tile { get; set; }

    /// <summary>A PC is placed here but nobody is using it in this session.</summary>
    public bool IsEmptySeat => Machine is not null && Tile is null;

    /// <summary>No PC placed here.</summary>
    public bool IsFree => Machine is null;
}

/// <summary>
/// Code from one student's screen, updated live (FR-T-12): the live view and each Focus Wall pane (FR-T-13). Read-only;
/// the document's text is replaced as the student types.
/// </summary>
public sealed partial class CodePaneViewModel(int sessionStudentId, bool dark) : ObservableObject
{
    private DateTime? _updatedAt;
    private bool _dark = dark;

    public int SessionStudentId { get; } = sessionStudentId;
    public TextDocument Document { get; } = new() { UndoStack = { SizeLimit = 0 } };

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string? Machine { get; set; }
    [ObservableProperty] public partial string Problem { get; set; } = "";
    [ObservableProperty] public partial IHighlightingDefinition? Highlighting { get; set; }
    [ObservableProperty] public partial string UpdatedText { get; set; } = "";
    [ObservableProperty] public partial bool HasCode { get; set; }
    [ObservableProperty] public partial string? RunSummary { get; set; }
    [ObservableProperty] public partial string? RunOutput { get; set; }

    private LanguageId? _language;

    public void Show(LiveCodeView view, IReadOnlyList<GradebookProblem> problems)
    {
        Name = view.StudentName;
        Machine = view.MachineName;
        if (view.Code is { } code)
        {
            HasCode = true;
            var problem = problems.FirstOrDefault(p => p.ProblemId == code.ProblemId);
            Problem = $"{problem?.Code} {problem?.Title} · {LanguageInfo.Get(code.Language).Name}".Trim();
            if (_language != code.Language)
            {
                _language = code.Language;
                Highlighting = EditorHighlighting.For(LanguageInfo.Get(code.Language), _dark);
            }
            if (Document.Text != code.Code) Document.Text = code.Code;
            _updatedAt = code.UpdatedAt;
        }
        else
        {
            HasCode = false;
            Problem = "No code yet";
        }
        RunSummary = view.Run is { } run ? $"Last Run: {run.Summary} · {run.At.ToLocalTime():h:mm:ss tt}" : null;
        RunOutput = view.Run?.Output;
        Tick();
    }

    public void SetTheme(bool dark)
    {
        _dark = dark;
        if (_language is { } l) Highlighting = EditorHighlighting.For(LanguageInfo.Get(l), dark);
    }

    /// <summary>"updated 12 s ago", refreshed every second.</summary>
    public void Tick()
    {
        if (_updatedAt is not { } at)
        {
            UpdatedText = "";
            return;
        }
        var ago = DateTime.UtcNow - at;
        UpdatedText = ago.TotalSeconds < 5 ? "typing now" : ago.TotalMinutes < 1 ? $"updated {(int)ago.TotalSeconds} s ago" : $"updated {(int)ago.TotalMinutes} min ago";
    }
}
