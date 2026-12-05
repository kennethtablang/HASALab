using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Protocol;
using HasaLab.Student.Editor;
using HasaLab.Student.Services;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

namespace HasaLab.Student.ViewModels;

/// <summary>A returned problem in the My Work list; its NEW / REPLY badge goes once the student opens it.</summary>
public sealed partial class MyWorkItem(MyWorkProblem problem, string activityTitle) : ObservableObject
{
    public MyWorkProblem Problem { get; } = problem;
    public string ActivityTitle { get; } = activityTitle;
    public string Title => Problem.ProblemTitle;
    public string Score => $"{Problem.FinalScore:0.##} / {Problem.MaxScore:0.##}";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsUnread))]
    public partial string? Badge { get; set; } = problem.IsNew ? "NEW" : problem.HasNewReply ? "REPLY" : null;

    public bool IsUnread => Badge is not null;
}

/// <summary>A returned activity: its total and its problems.</summary>
public sealed record MyWorkGroup(MyWorkActivity Activity, IReadOnlyList<MyWorkItem> Items)
{
    public string Title => Activity.ActivityTitle;
    public string Details => $"{Activity.SectionCode} · {Activity.SessionDate.ToLocalTime():MMM d, yyyy} · {Activity.Total:0.##} / {Activity.Max:0.##}";
}

public sealed record MyWorkLine(string Icon, string Text);

/// <summary>
/// My Work (FR-S-18–20): work the teacher reviewed and returned, with the score breakdown, the code annotated with the
/// teacher's (and HASA Mentor's) comments, and "Request clarification". Only in Home mode: during a session it's closed,
/// so earlier feedback can't be looked up in a graded session.
/// </summary>
public sealed partial class MyWorkViewModel : ObservableObject
{
    private readonly AccountViewModel _account;
    private readonly ThemeService _theme;

    public MyWorkViewModel(AccountViewModel account, ThemeService theme)
    {
        _account = account;
        _theme = theme;
        _account.PropertyChanged += OnAccountChanged;
        _theme.ThemeChanged += _ =>
        {
            if (_detail is { } d) Highlighting = EditorHighlighting.For(LanguageInfo.Get(d.Language), _theme.IsDark);
        };
        _account.WorkReturned += notice =>
        {
            if (!IsAvailable) return;   // in a session: picked up when it ends
            if (!IsOpen) Toast = $"New feedback: your instructor returned {notice.ProblemCount} problem{(notice.ProblemCount == 1 ? "" : "s")} from \"{notice.ActivityTitle}\".";
            _ = RefreshAsync();
        };
        _account.ClarificationAnswered += id =>
        {
            if (!IsAvailable) return;
            if (!IsOpen) Toast = "Your instructor answered your question.";
            _ = RefreshAsync(reopen: id);
        };
    }

    public ObservableCollection<MyWorkGroup> Groups { get; } = [];
    [ObservableProperty] public partial bool IsOpen { get; set; }
    [ObservableProperty] public partial bool IsLoading { get; set; }
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial string? Toast { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ButtonLabel), nameof(HasUnread))] public partial int Unread { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasDetail))] public partial MyWorkItem? Selected { get; set; }

    /// <summary>Signed in and not in a live session.</summary>
    public bool IsAvailable => _account.IsSignedIn && !_account.IsInSession;
    public string ButtonLabel => Unread > 0 ? $"My Work ({Unread})" : "My Work";
    public bool HasUnread => Unread > 0;
    public string EmptyText => "Nothing returned yet. When your instructor reviews and returns your work, it appears here.";
    public bool IsEmpty => Groups.Count == 0 && !IsLoading && Error is null;

    // ── The open problem ──
    private MyWorkDetail? _detail;
    public bool HasDetail => _detail is not null && Selected is not null;
    public TextDocument Code { get; } = new();
    public ObservableCollection<CodeMarker> Markers { get; } = [];
    public ObservableCollection<MyWorkCriterion> Criteria { get; } = [];
    public ObservableCollection<MyWorkLine> Strengths { get; } = [];
    public ObservableCollection<MyWorkImprovement> Improvements { get; } = [];
    public ObservableCollection<MyWorkLine> Comments { get; } = [];
    public ObservableCollection<MyWorkClarification> Clarifications { get; } = [];
    [ObservableProperty] public partial IHighlightingDefinition? Highlighting { get; set; }
    [ObservableProperty] public partial string Header { get; set; } = "";
    [ObservableProperty] public partial string Total { get; set; } = "";
    [ObservableProperty] public partial string Breakdown { get; set; } = "";
    [ObservableProperty] public partial string TestsText { get; set; } = "";
    [ObservableProperty] public partial string? Summary { get; set; }
    [ObservableProperty] public partial string? TeacherComment { get; set; }
    [ObservableProperty] public partial string? AiLabel { get; set; }
    [ObservableProperty] public partial bool CanAsk { get; set; }
    [ObservableProperty] public partial string Question { get; set; } = "";
    [ObservableProperty] public partial string? AskNote { get; set; }
    public int MaxQuestion => ClarificationLimits.MaxMessageChars;
    public bool HasComments => Comments.Count > 0;
    public bool HasCriteria => Criteria.Count > 0;
    public bool HasStrengths => Strengths.Count > 0;
    public bool HasImprovements => Improvements.Count > 0;

    private void SectionsChanged()
    {
        OnPropertyChanged(nameof(HasDetail));
        OnPropertyChanged(nameof(HasComments));
        OnPropertyChanged(nameof(HasCriteria));
        OnPropertyChanged(nameof(HasStrengths));
        OnPropertyChanged(nameof(HasImprovements));
    }

    private void OnAccountChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(AccountViewModel.IsSignedIn) or nameof(AccountViewModel.IsInSession))) return;
        OnPropertyChanged(nameof(IsAvailable));
        if (!IsAvailable) IsOpen = false;
        if (!_account.IsSignedIn)
        {
            Groups.Clear();
            ClearDetail();
            Unread = 0;
            Toast = null;
        }
        else if (IsAvailable) _ = RefreshAsync();
    }

    [RelayCommand]
    private async Task OpenAsync()
    {
        if (!IsAvailable) return;
        IsOpen = true;
        Toast = null;
        await RefreshAsync();
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private void DismissToast() => Toast = null;

    [RelayCommand]
    private async Task RefreshAsync(long? reopen = null)
    {
        if (!IsAvailable) return;
        IsLoading = true;
        Error = null;
        try
        {
            var work = await _account.GetMyWorkAsync();
            var keep = reopen ?? Selected?.Problem.SubmissionId;
            Groups.Clear();
            foreach (var a in work) Groups.Add(new MyWorkGroup(a, [.. a.Problems.Select(p => new MyWorkItem(p, a.ActivityTitle))]));
            Unread = Groups.Sum(g => g.Items.Count(i => i.IsUnread));
            if (IsOpen && keep is { } id && Groups.SelectMany(g => g.Items).FirstOrDefault(i => i.Problem.SubmissionId == id) is { } item)
            {
                Selected = null;
                Selected = item;
            }
        }
        catch (HubClientException e)
        {
            Error = e.Message;
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    partial void OnSelectedChanged(MyWorkItem? value)
    {
        ClearDetail();
        if (value is not null) _ = LoadDetailAsync(value);
    }

    private async Task LoadDetailAsync(MyWorkItem item)
    {
        try
        {
            var d = await _account.GetMyWorkDetailAsync(item.Problem.SubmissionId);
            if (Selected?.Problem.SubmissionId != d.SubmissionId) return;
            Show(d);
            if (item.IsUnread)
            {
                item.Badge = null;
                Unread = Math.Max(0, Unread - 1);
            }
        }
        catch (HubClientException e)
        {
            Error = e.Message;
        }
    }

    private void Show(MyWorkDetail d)
    {
        _detail = d;
        Header = $"{d.ActivityTitle} · {d.ProblemTitle} · {LanguageInfo.Get(d.Language).Name}";
        Total = $"{d.FinalScore:0.##} / {d.MaxScore:0.##}";
        Breakdown = d.QualityPoints is { } q
            ? $"Correctness (tests) {d.CorrectnessPoints:0.##} / {d.CorrectnessMax:0.##}  ·  Code quality {q:0.##} / {d.QualityMax:0.##}"
            : $"Scored by the tests: {d.CorrectnessPoints:0.##} / {d.CorrectnessMax:0.##}";
        TestsText = d.Tests is { } t ? $"{WorkspaceViewModel.VerdictName(t.Verdict)} · {t.PassedCount} of {t.TotalCount} tests passed" : "";
        Summary = string.IsNullOrWhiteSpace(d.Summary) ? null : d.Summary;
        TeacherComment = string.IsNullOrWhiteSpace(d.TeacherComment) ? null : d.TeacherComment;
        AiLabel = d.AiAssisted ? "Feedback was AI-assisted and reviewed by your instructor." : null;
        foreach (var c in d.Criteria) Criteria.Add(c);
        foreach (var s in d.Strengths) Strengths.Add(new MyWorkLine("✓", s));
        foreach (var i in d.Improvements) Improvements.Add(i);
        foreach (var l in d.LineComments.OrderBy(l => l.StartLine))
            Comments.Add(new MyWorkLine(Icon(l.Severity), $"Line {l.StartLine}{(l.EndLine > l.StartLine ? "–" + l.EndLine : "")}: {l.Comment}"));
        foreach (var c in d.Clarifications) Clarifications.Add(c);
        CanAsk = d.CanAskClarification;
        AskNote = d.CanAskClarification ? null
            : d.Clarifications.Any(c => c.Reply is null) ? "Your instructor hasn't answered your last question yet."
            : "You've asked the most questions allowed for this problem. Talk to your instructor in class.";
        Highlighting = EditorHighlighting.For(LanguageInfo.Get(d.Language), _theme.IsDark);
        Code.Text = d.Code;
        foreach (var l in d.LineComments)
        {
            if (l.StartLine < 1 || l.StartLine > Code.LineCount) continue;
            var severity = l.Severity == LineCommentSeverity.Warning ? MarkerSeverity.Warning : MarkerSeverity.Hint;
            Markers.Add(new CodeMarker(Code, l.StartLine, Math.Min(Math.Max(l.StartLine, l.EndLine), Code.LineCount), severity,
                l.ByTeacher ? MarkerSource.Teacher : MarkerSource.Mentor, l.Comment));
        }
        SectionsChanged();
    }

    private static string Icon(LineCommentSeverity s) => s switch
    {
        LineCommentSeverity.Warning => "⚠",
        LineCommentSeverity.Suggestion => "💡",
        _ => "ℹ",
    };

    private void ClearDetail()
    {
        _detail = null;
        Criteria.Clear();
        Strengths.Clear();
        Improvements.Clear();
        Comments.Clear();
        Clarifications.Clear();
        Markers.Clear();
        Code.Text = "";
        Question = "";
        AskNote = null;
        CanAsk = false;
        SectionsChanged();
    }

    /// <summary>FR-S-20: the question goes to the instructor's inbox.</summary>
    [RelayCommand]
    private async Task AskAsync()
    {
        if (_detail is not { } d || string.IsNullOrWhiteSpace(Question)) return;
        try
        {
            var sent = await _account.ClarifyAsync(d.SubmissionId, Question);
            Clarifications.Add(sent);
            Question = "";
            CanAsk = false;
            AskNote = "Sent. Your instructor's answer will appear here.";
        }
        catch (HubClientException e)
        {
            AskNote = e.Message;
        }
    }
}
