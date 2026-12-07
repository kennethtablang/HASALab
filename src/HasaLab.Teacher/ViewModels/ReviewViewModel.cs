using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Teaching;
using HasaLab.Student.Editor;
using HasaLab.Teacher.Services;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A row of the review queue.</summary>
public sealed record ReviewRowView(ReviewRow Row, string Student, string Problem, string State, string Score, string? Note, ReviewState Kind, bool HasQuestion);

/// <summary>A rubric criterion the teacher scores (the AI's score beside it).</summary>
public sealed partial class CriterionScoreRow(ReviewCriterion c) : ObservableObject
{
    public int CriterionId { get; } = c.CriterionId;
    public string Name { get; } = c.Name;
    public string Description { get; } = c.Description;
    public int Max { get; } = c.Max;
    public string MaxText => $"/ {Max}";
    public string AiText { get; } = c.AiScore is { } ai ? $"AI: {ai:0.##}" : "";
    [ObservableProperty] public partial string Score { get; set; } = c.Score?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
    [ObservableProperty] public partial string Justification { get; set; } = c.Justification ?? "";
}

public sealed partial class TextRow(string text) : ObservableObject
{
    [ObservableProperty] public partial string Text { get; set; } = text;
}

public sealed partial class ImprovementEditRow(ReviewImprovement i) : ObservableObject
{
    [ObservableProperty] public partial string Title { get; set; } = i.Title;
    [ObservableProperty] public partial string Explanation { get; set; } = i.Explanation;
    [ObservableProperty] public partial string Line { get; set; } = i.Line?.ToString(CultureInfo.InvariantCulture) ?? "";
    [ObservableProperty] public partial string Example { get; set; } = i.Example ?? "";
}

public sealed partial class LineCommentRow(ReviewLineComment l, IReadOnlyList<Choice<LineCommentSeverity>> severities) : ObservableObject
{
    public IReadOnlyList<Choice<LineCommentSeverity>> Severities { get; } = severities;
    public bool ByTeacher { get; } = l.ByTeacher;
    public string Origin => ByTeacher ? "You" : "AI";
    [ObservableProperty] public partial string Line { get; set; } = l.StartLine.ToString(CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string EndLine { get; set; } = l.EndLine.ToString(CultureInfo.InvariantCulture);
    [ObservableProperty] public partial Choice<LineCommentSeverity> Severity { get; set; } = severities.First(s => s.Value == l.Severity);
    [ObservableProperty] public partial string Comment { get; set; } = l.Comment;
}

/// <summary>
/// Results → Review (§13.8, FR-T-31–33): the session's final submissions with HASA Mentor's drafts; the teacher edits
/// scores and feedback, approves, and returns work to the students. HASA Mentor's own version is kept for the audit.
/// </summary>
public sealed partial class ReviewViewModel(ConsoleHost host, TeacherContext teacher, ThemeService theme) : PageViewModel
{
    private int _sessionId;
    private List<ReviewRow> _all = [];
    private ReviewDetail? _detail;
    private bool _showing;
    private bool _watching;

    public static IReadOnlyList<Choice<LineCommentSeverity>> SeverityChoices { get; } =
        [new(LineCommentSeverity.Warning, "⚠ Problem"), new(LineCommentSeverity.Suggestion, "💡 Suggestion"), new(LineCommentSeverity.Info, "ℹ Note")];

    public IReadOnlyList<Choice<int>> Filters { get; } =
        [new(0, "Everything"), new(1, "To review"), new(2, "Approved, not returned"), new(3, "Returned"), new(4, "With a question")];

    public ObservableCollection<ReviewRowView> Rows { get; } = [];
    [ObservableProperty] public partial Choice<int>? Filter { get; set; }
    [ObservableProperty] public partial string Progress { get; set; } = "";
    [ObservableProperty] public partial string AiProgress { get; set; } = "";
    [ObservableProperty] public partial bool SessionEnded { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasDetail))] public partial ReviewRowView? SelectedRow { get; set; }
    public bool HasDetail => SelectedRow is not null && _detail is not null;

    // ── The open review ──
    public TextDocument Code { get; } = new();
    public ObservableCollection<CodeMarker> Markers { get; } = [];
    public ObservableCollection<CriterionScoreRow> Criteria { get; } = [];
    public ObservableCollection<TextRow> Strengths { get; } = [];
    public ObservableCollection<ImprovementEditRow> Improvements { get; } = [];
    public ObservableCollection<LineCommentRow> LineComments { get; } = [];
    public ObservableCollection<ClarificationItem> Questions { get; } = [];
    [ObservableProperty] public partial IHighlightingDefinition? Highlighting { get; set; }
    [ObservableProperty] public partial string Header { get; set; } = "";
    [ObservableProperty] public partial string TestsText { get; set; } = "";
    [ObservableProperty] public partial string? CompileOutput { get; set; }
    [ObservableProperty] public partial string? Remark { get; set; }
    [ObservableProperty] public partial bool GradeQuality { get; set; }
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial string TeacherComment { get; set; } = "";
    [ObservableProperty] public partial string ScoreText { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEdit))] public partial bool IsReturned { get; set; }
    [ObservableProperty] public partial bool IsDirty { get; set; }
    public bool CanEdit => !IsReturned;

    /// <summary>The line the cursor is on in the code (set by the view), where a new line comment goes.</summary>
    public int CaretLine { get; set; } = 1;

    public async Task ShowSessionAsync(int labSessionId)
    {
        _sessionId = labSessionId;
        _all = [];
        Rows.Clear();
        Clear();
        Filter ??= Filters[0];
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        if (_sessionId == 0) return;
        Watch();
        ReviewQueue? queue = null;
        EvaluationProgress? ai = null;
        if (!await RunAsync(async () =>
            {
                queue = await host.RunAsync<ReviewService, ReviewQueue>(r => r.QueueAsync(teacher.TeacherId, _sessionId));
                ai = await host.RunAsync<EvaluationService, EvaluationProgress>(e => e.ProgressAsync(teacher.TeacherId, _sessionId));
            }, busy: false))
            return;
        _all = [.. queue!.Rows];
        SessionEnded = queue.SessionEnded;
        Progress = queue.Total == 0
            ? "No submissions to review in this session."
            : $"{queue.Reviewed} / {queue.Total} reviewed · {queue.Returned} returned" + (queue.WaitingForAi > 0 ? $" · {queue.WaitingForAi} waiting for the AI" : "") +
              (queue.SessionEnded ? "" : " · the session is still running: end it before returning work");
        AiProgress = ai!.Rows.Count == 0 ? "HASA Mentor hasn't evaluated this session."
            : $"HASA Mentor: {ai.Drafted} drafted" + (ai.Queued + ai.Running > 0 ? $", {ai.Queued + ai.Running} in the queue" : "") +
              (ai.Deferred > 0 ? $", {ai.Deferred} waiting for an AI" : "") + (ai.NeedsReview + ai.Failed > 0 ? $", {ai.NeedsReview + ai.Failed} need you" : "");
        ApplyFilter();
    }

    /// <summary>Refreshes while HASA Mentor works or a student asks something.</summary>
    private void Watch()
    {
        if (_watching) return;
        _watching = true;
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (host.Services.GetService(typeof(EvaluationService)) is EvaluationService evaluations)
            evaluations.Changed += id => { if (id == _sessionId) dispatcher?.BeginInvoke(() => _ = LoadAsync()); };
        host.Events.ClarificationRequested += id => { if (id == teacher.TeacherId) dispatcher?.BeginInvoke(() => _ = LoadAsync()); };
    }

    partial void OnFilterChanged(Choice<int>? value) => ApplyFilter();

    /// <summary>
    /// Rebuilds the list (also on background refreshes while HASA Mentor works). The open review stays open, with its
    /// unsaved edits: clearing the list makes the ListBox report "nothing selected" for a moment, which must neither
    /// save nor reload it. Only when the open row is filtered out is it saved as a draft and closed.
    /// </summary>
    private void ApplyFilter()
    {
        var keep = SelectedRow?.Row.SubmissionId;
        var keptState = SelectedRow?.State;
        var filter = Filter?.Value ?? 0;
        _showing = true;
        try
        {
            Rows.Clear();
            foreach (var r in _all.Where(r => filter switch
                     {
                         1 => r.State is ReviewState.NotStarted or ReviewState.Draft,
                         2 => r.State == ReviewState.Approved,
                         3 => r.State == ReviewState.Returned,
                         4 => r.OpenClarifications > 0,
                         _ => true,
                     }))
                Rows.Add(View(r));
            SelectedRow = Rows.FirstOrDefault(r => r.Row.SubmissionId == keep);
        }
        finally
        {
            _showing = false;
        }
        if (SelectedRow is null && _detail is not null)
        {
            if (IsDirty && CanEdit && SessionEnded) _ = SaveCoreAsync(approve: false, quiet: true);   // the draft is taken before it returns
            Clear();
        }
        else if (SelectedRow is { } row && row.State != keptState && !IsDirty)
            _ = OpenAsync(row.Row.SubmissionId);   // e.g. the AI's draft arrived for the open row: show it (nothing unsaved to lose)
    }

    private static ReviewRowView View(ReviewRow r)
    {
        var state = r.State switch
        {
            ReviewState.Returned => r.StudentViewed ? "✓ Returned · seen" : "✓ Returned",
            ReviewState.Approved => "● Approved",
            ReviewState.Draft => "✎ Draft",
            _ => r.AiStatus switch
            {
                AiEvaluationStatus.Drafted => "AI draft ready",
                AiEvaluationStatus.Queued or AiEvaluationStatus.Running => "⏳ AI evaluating",
                AiEvaluationStatus.Deferred => "⏳ Waiting for an AI",
                AiEvaluationStatus.NeedsManualReview or AiEvaluationStatus.Failed => "⚠ AI failed: grade by hand",
                _ => "No AI draft",
            },
        };
        var score = r.FinalScore is { } f ? $"{f:0.##} / {r.Points:0.##}" : $"tests {r.Score:0.##} / {r.Points:0.##}";
        return new ReviewRowView(r, r.StudentName, r.ProblemCode, state, score, r.OpenClarifications > 0 ? $"❓ {r.OpenClarifications} question" : null, r.State,
            r.OpenClarifications > 0);
    }

    partial void OnSelectedRowChanging(ReviewRowView? oldValue, ReviewRowView? newValue)
    {
        // Keep the edits: switching to another student saves the open review as a draft.
        if (!_showing && oldValue is not null && IsDirty && CanEdit && _detail is not null && SessionEnded)
            _ = SaveCoreAsync(approve: false, quiet: true);
    }

    partial void OnSelectedRowChanged(ReviewRowView? value)
    {
        if (_showing && (value is null || _detail?.Row.SubmissionId == value.Row.SubmissionId)) return;   // a list rebuild, not a new choice
        Clear();
        if (value is null) return;
        _ = OpenAsync(value.Row.SubmissionId);
    }

    private async Task OpenAsync(long submissionId)
    {
        ReviewDetail? d = null;
        if (!await RunAsync(async () => d = await host.RunAsync<ReviewService, ReviewDetail>(r => r.OpenAsync(teacher.TeacherId, submissionId)), busy: false))
            return;
        Show(d!);
    }

    private void Show(ReviewDetail d)
    {
        _loading = true;
        _detail = d;
        Header = $"{d.Row.StudentName} · {d.Row.ProblemCode} {d.ProblemTitle} · {LanguageInfo.Get(d.Language).Name}";
        TestsText = d.TotalTests > 0 ? $"Tests: {d.PassedTests} / {d.TotalTests} passed · {VerdictText.Of(d.Row.Verdict)} · {d.Row.Score:0.##} / {d.Row.Points:0.##} points"
            : $"{VerdictText.Of(d.Row.Verdict)} · {d.Row.Score:0.##} / {d.Row.Points:0.##} points";
        CompileOutput = string.IsNullOrWhiteSpace(d.CompileOutput) ? null : d.CompileOutput;
        Remark = d.ReplacedByNewAi ? "A newer AI evaluation (Regenerate) replaced the scores you saved earlier; your comment is kept. Approve it again before returning it."
            : d.QualityCapped ? "No test passed, so code quality counts 0 (AI page: \"Quality points need at least one passed test\")."
            : d.AiEvaluationId is null && d.Row.ProblemType != ProblemType.FillBlanks ? "No AI draft: grade by hand, or return it with the test score alone."
            : null;
        GradeQuality = d.GradeQuality;
        Summary = d.Summary ?? "";
        TeacherComment = d.TeacherComment ?? "";
        IsReturned = d.Row.State == ReviewState.Returned;
        Criteria.Clear();
        foreach (var c in d.Criteria) Criteria.Add(Track(new CriterionScoreRow(c)));
        Strengths.Clear();
        foreach (var s in d.Strengths) Strengths.Add(Track(new TextRow(s)));
        Improvements.Clear();
        foreach (var i in d.Improvements) Improvements.Add(Track(new ImprovementEditRow(i)));
        LineComments.Clear();
        foreach (var l in d.LineComments) LineComments.Add(Track(new LineCommentRow(l, SeverityChoices)));
        Questions.Clear();
        foreach (var q in d.Clarifications) Questions.Add(q);
        Highlighting = EditorHighlighting.For(LanguageInfo.Get(d.Language), theme.IsDark);
        Code.Text = d.Code;
        ShowMarkers();
        UpdateScore();
        OnPropertyChanged(nameof(HasDetail));
        IsDirty = false;
        _loading = false;
    }

    private bool _loading;

    private T Track<T>(T row) where T : INotifyPropertyChanged
    {
        row.PropertyChanged += (_, _) => Edited();
        return row;
    }

    private void Edited()
    {
        if (_loading) return;
        IsDirty = true;
        UpdateScore();
        ShowMarkers();
    }

    partial void OnGradeQualityChanged(bool value) => Edited();
    partial void OnSummaryChanged(string value) => Edited();
    partial void OnTeacherCommentChanged(string value) => Edited();

    private void Clear()
    {
        _loading = true;
        _detail = null;
        Criteria.Clear();
        Strengths.Clear();
        Improvements.Clear();
        LineComments.Clear();
        Questions.Clear();
        Markers.Clear();
        Code.Text = "";
        Remark = null;
        IsDirty = false;
        OnPropertyChanged(nameof(HasDetail));
        _loading = false;
    }

    /// <summary>The score as it would be returned now (§13.7.2).</summary>
    private void UpdateScore()
    {
        if (_detail is not { } d) return;
        decimal? quality = null;
        if (GradeQuality)
            quality = d.QualityCapped ? 0 : Criteria.Sum(c => decimal.TryParse(c.Score, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : 0);
        var s = ReviewScoring.Of(d.Row.Score, d.Row.Points, d.CorrectnessWeight, quality, GradeQuality ? Criteria.Sum(c => c.Max) : null);
        ScoreText = s.Quality is { } q
            ? $"Tests {s.Correctness:0.##} / {s.CorrectnessMax:0.##} + code quality {q:0.##} / {s.QualityMax:0.##} = {s.Final:0.##} / {s.Max:0.##}"
            : $"Tests only: {s.Final:0.##} / {s.Max:0.##}";
    }

    private void ShowMarkers()
    {
        Markers.Clear();
        if (Code.LineCount == 0) return;
        foreach (var l in LineComments)
        {
            if (!int.TryParse(l.Line, out var start) || start < 1 || start > Code.LineCount) continue;
            var end = int.TryParse(l.EndLine, out var e) ? e : start;
            var severity = l.Severity.Value == LineCommentSeverity.Warning ? MarkerSeverity.Warning : MarkerSeverity.Hint;
            Markers.Add(new CodeMarker(Code, start, Math.Max(start, end), severity, l.ByTeacher ? MarkerSource.Teacher : MarkerSource.Mentor, l.Comment));
        }
    }

    // ── Editing lists ──

    [RelayCommand] private void AddStrength() => Strengths.Add(Track(new TextRow("")));
    [RelayCommand] private void RemoveStrength(TextRow? row) { if (row is not null && Strengths.Remove(row)) Edited(); }
    [RelayCommand] private void AddImprovement() => Improvements.Add(Track(new ImprovementEditRow(new ReviewImprovement("", "", null, null))));
    [RelayCommand] private void RemoveImprovement(ImprovementEditRow? row) { if (row is not null && Improvements.Remove(row)) Edited(); }

    [RelayCommand]
    private void AddLineComment(int? line)
    {
        var at = Math.Clamp(line ?? CaretLine, 1, Math.Max(1, Code.LineCount));
        LineComments.Add(Track(new LineCommentRow(new ReviewLineComment(at, at, LineCommentSeverity.Suggestion, "", true), SeverityChoices)));
        Edited();
    }

    [RelayCommand]
    private void RemoveLineComment(LineCommentRow? row)
    {
        if (row is null || !LineComments.Remove(row)) return;
        Edited();
        ShowMarkers();
    }

    // ── Save, approve, return (FR-T-31, 32) ──

    private ReviewDraft? BuildDraft()
    {
        if (_detail is not { } d) return null;
        var scores = new List<ReviewScore>();
        foreach (var c in Criteria)
        {
            decimal? score = null;
            if (!string.IsNullOrWhiteSpace(c.Score))
            {
                if (!decimal.TryParse(c.Score, NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
                {
                    Error = $"The score for \"{c.Name}\" must be a number.";
                    return null;
                }
                score = v;
            }
            scores.Add(new ReviewScore(c.CriterionId, score, c.Justification));
        }
        var lines = new List<ReviewLineComment>();
        foreach (var l in LineComments)
        {
            if (string.IsNullOrWhiteSpace(l.Comment)) continue;
            if (!int.TryParse(l.Line, out var start))
            {
                Error = "Each line comment needs a line number.";
                return null;
            }
            var end = int.TryParse(l.EndLine, out var e) ? e : start;
            lines.Add(new ReviewLineComment(start, Math.Max(start, end), l.Severity.Value, l.Comment, l.ByTeacher));
        }
        var improvements = Improvements.Select(i => new ReviewImprovement(i.Title, i.Explanation, int.TryParse(i.Line, out var n) ? n : null,
            string.IsNullOrWhiteSpace(i.Example) ? null : i.Example)).ToList();
        return new ReviewDraft(d.Row.SubmissionId, GradeQuality, scores, Summary, [.. Strengths.Select(s => s.Text).Where(t => !string.IsNullOrWhiteSpace(t))],
            improvements, lines, TeacherComment);
    }

    private async Task<bool> SaveCoreAsync(bool approve, bool quiet = false)
    {
        Error = null;
        if (BuildDraft() is not { } draft) return false;
        ReviewScoring? scoring = null;
        if (!await RunAsync(async () => scoring = await host.RunAsync<ReviewService, ReviewScoring>(r => r.SaveAsync(teacher.TeacherId, draft, approve)), busy: false))
            return false;
        IsDirty = false;
        if (!quiet) Notice = approve ? $"Approved: {scoring!.Final:0.##} / {scoring.Max:0.##}." : "Draft saved.";
        return true;
    }

    [RelayCommand]
    private async Task SaveDraftAsync()
    {
        var id = _detail?.Row.SubmissionId;
        if (await SaveCoreAsync(approve: false)) await RefreshAsync(id);
    }

    [RelayCommand]
    private async Task ApproveAsync()
    {
        var id = _detail?.Row.SubmissionId;
        if (!await SaveCoreAsync(approve: true)) return;
        await RefreshAsync(id);
        // Next one to review, so the teacher can go down the list.
        var next = Rows.SkipWhile(r => r.Row.SubmissionId != id).Skip(1).FirstOrDefault(r => r.Kind is ReviewState.NotStarted or ReviewState.Draft);
        if (next is not null) SelectedRow = next;
    }

    /// <summary>Approves this one and returns it to the student now.</summary>
    [RelayCommand]
    private async Task ReturnOneAsync()
    {
        if (_detail is not { } d) return;
        if (d.Row.State != ReviewState.Approved || IsDirty)
            if (!await SaveCoreAsync(approve: true)) return;
        ReturnResult? result = null;
        if (await RunAsync(async () => result = await host.RunAsync<ReviewService, ReturnResult>(r =>
                r.ReturnAsync(teacher.TeacherId, _sessionId, [d.Row.SubmissionId], approveAll: false)), busy: false))
            Notice = result!.Returned == 1 ? $"Returned to {d.Row.StudentName}." : "Nothing was returned.";
        await RefreshAsync(d.Row.SubmissionId);
    }

    [RelayCommand]
    private Task ReturnApprovedAsync() => ReturnAsync(approveAll: false);

    [RelayCommand]
    private Task ApproveAllAndReturnAsync() => ReturnAsync(approveAll: true);

    private async Task ReturnAsync(bool approveAll)
    {
        if (_sessionId == 0) return;
        if (IsDirty && CanEdit && _detail is not null && !await SaveCoreAsync(approve: false, quiet: true)) return;
        ReturnResult? result = null;
        if (!await RunAsync(async () => result = await host.RunAsync<ReviewService, ReturnResult>(r =>
                r.ReturnAsync(teacher.TeacherId, _sessionId, null, approveAll)), busy: false))
            return;
        var r = result!;
        Notice = (r.Returned == 0 ? "Nothing to return." : $"Returned {r.Returned} item{(r.Returned == 1 ? "" : "s")}. Students online were told at once.") +
                 (r.WaitingForAi > 0 ? $" {r.WaitingForAi} still waiting for HASA Mentor: open one to grade it by hand, or wait." : "") +
                 (r.NotApproved > 0 ? $" {r.NotApproved} draft{(r.NotApproved == 1 ? "" : "s")} not approved yet." : "");
        await RefreshAsync(_detail?.Row.SubmissionId);
    }

    [RelayCommand]
    private async Task EvaluateAllAsync()
    {
        if (_sessionId == 0) return;
        var count = 0;
        if (await RunAsync(async () => count = await host.RunAsync<EvaluationService, int>(e => e.QueueAsync(teacher.TeacherId, _sessionId)), busy: false))
        {
            Notice = count == 0 ? "Everything is already evaluated or in the AI queue." : $"{count} submission{(count == 1 ? "" : "s")} added to the AI queue.";
            await LoadAsync();
        }
    }

    /// <summary>Asks HASA Mentor for a fresh draft of this student's work (the current edits give way to it).</summary>
    [RelayCommand]
    private async Task RegenerateAsync()
    {
        if (_detail is not { } d || IsReturned) return;
        if (d.Row.ProblemType == ProblemType.FillBlanks)
        {
            Notice = "Fill-in-the-blank answers aren't evaluated by HASA Mentor.";
            return;
        }
        if (await RunAsync(() => host.RunAsync<EvaluationService, int>(e => e.QueueAsync(teacher.TeacherId, _sessionId, [d.Row.SessionStudentId], regenerate: true)), busy: false))
        {
            Notice = $"HASA Mentor will evaluate {d.Row.StudentName}'s work again; the new draft replaces the scores when it's ready.";
            await LoadAsync();
        }
    }

    private async Task RefreshAsync(long? submissionId)
    {
        await LoadAsync();
        if (submissionId is { } id && Rows.FirstOrDefault(r => r.Row.SubmissionId == id) is { } row)
        {
            _showing = true;
            SelectedRow = row;
            _showing = false;
            await OpenAsync(id);
        }
    }
}
