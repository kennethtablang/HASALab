using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Hub.Teaching;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

public sealed record SessionItem(SessionSummary Session)
{
    public string Title => $"{Session.ActivityTitle} · {Session.SectionCode}";
    public string Details =>
        (Session.StartedAt is { } s ? DateTime.SpecifyKind(s, DateTimeKind.Utc).ToLocalTime().ToString("MMM d, yyyy h:mm tt") : "Not started") +
        $" · {Session.Joined} joined" + (Session.Status == LabSessionStatus.Ended ? "" : " · LIVE");
}

/// <summary>One gradebook cell as shown: "10", "—" (no submission) with attempts underneath.</summary>
public sealed record GradeCellView(string Score, string Attempts, bool Solved, bool Empty, string ToolTip);

public sealed record GradeRowView(string StudentNumber, string Name, bool Joined, IReadOnlyList<GradeCellView> Cells, string Total);

/// <summary>FR-T-21: one problem's line in the Problems tab.</summary>
public sealed record ProblemStatView(string Code, string Title, string Solved, string Attempted, string AverageAttempts, string CommonVerdict,
    string MedianTime, string Languages, double SolveRate);

/// <summary>FR-T-22: one flagged pair in the Similarity tab.</summary>
public sealed record SimilarPairView(SimilarPair Pair, string Problem, string Language, string Percent, string First, string Second, string Times);

/// <summary>A student to play back (FR-T-20).</summary>
public sealed record PlaybackStudent(int SessionStudentId, string Label)
{
    public override string ToString() => Label;   // the app's ComboBox shows the selected item's text
}

/// <summary>One evaluation in the AI evaluation tab (FR-T-30).</summary>
public sealed record EvalRowView(HasaLab.Hub.Judging.EvaluationRow Row, string Student, string Problem, string Status, string Quality, string? Note, bool IsDone);

/// <summary>A criterion score in the evaluation detail.</summary>
public sealed record EvalCriterionView(string Criterion, string Score, string? Justification);

/// <summary>A problem in the student's timeline.</summary>
public sealed record PlaybackProblem(int ProblemId, string Label, IReadOnlyList<TimelineEvent> Events)
{
    public override string ToString() => Label;
}

/// <summary>
/// Spec 8.3: per-session gradebook (FR-T-19), problem statistics (FR-T-21), the similarity check (FR-T-22), code playback
/// (FR-T-20), and export to CSV or Excel (FR-T-23).
/// </summary>
public sealed partial class ResultsPageViewModel(ConsoleHost host, TeacherContext teacher, ThemeService theme) : PageViewModel
{
    private Gradebook? _book;
    private IReadOnlyList<ProblemStats> _stats = [];
    private int _sessionId;

    /// <summary>0 Gradebook, 1 Problems, 2 Similarity, 3 Playback, 4 AI evaluation.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsGradebookTab), nameof(IsProblemsTab), nameof(IsSimilarityTab), nameof(IsPlaybackTab), nameof(IsEvaluationTab))]
    public partial int Tab { get; set; }

    public bool IsEvaluationTab => Tab == 4;

    public bool IsGradebookTab => Tab == 0;
    public bool IsProblemsTab => Tab == 1;
    public bool IsSimilarityTab => Tab == 2;
    public bool IsPlaybackTab => Tab == 3;

    [RelayCommand]
    private async Task ShowTabAsync(string? index)
    {
        Tab = int.TryParse(index, out var t) ? t : 0;
        if (Tab == 2 && !_similarityLoaded) await CheckSimilarityAsync();
        if (Tab == 3 && PlaybackStudents.Count == 0) await LoadPlaybackStudentsAsync();
        if (Tab == 4) await LoadEvaluationsAsync();
    }

    // ── AI evaluation (FR-T-30; reviewing and returning is Phase 11) ─────────────────────

    public ObservableCollection<EvalRowView> Evaluations { get; } = [];
    public ObservableCollection<EvalCriterionView> EvalCriteria { get; } = [];
    public ObservableCollection<string> EvalStrengths { get; } = [];
    public ObservableCollection<string> EvalImprovements { get; } = [];
    public ObservableCollection<string> EvalLineComments { get; } = [];
    public ICSharpCode.AvalonEdit.Document.TextDocument EvalCode { get; } = new();

    [ObservableProperty] public partial string EvalProgress { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasEvalDetail))] public partial EvalRowView? SelectedEvaluation { get; set; }
    [ObservableProperty] public partial string? EvalSummary { get; set; }
    [ObservableProperty] public partial string EvalHeader { get; set; } = "";
    [ObservableProperty] public partial ICSharpCode.AvalonEdit.Highlighting.IHighlightingDefinition? EvalHighlighting { get; set; }
    public bool HasEvalDetail => SelectedEvaluation is { IsDone: true };

    private bool _watchingEvaluations;

    private async Task LoadEvaluationsAsync()
    {
        if (_sessionId == 0) return;
        if (!_watchingEvaluations)
        {
            // The queue works in the background: refresh while this tab is open.
            var service = host.Services.GetService(typeof(HasaLab.Hub.Judging.EvaluationService)) as HasaLab.Hub.Judging.EvaluationService;
            if (service is not null)
            {
                service.Changed += id =>
                {
                    if (id == _sessionId && IsEvaluationTab) System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => _ = LoadEvaluationsAsync());
                };
                _watchingEvaluations = true;
            }
        }
        HasaLab.Hub.Judging.EvaluationProgress? progress = null;
        if (!await RunAsync(async () => progress = await host.RunAsync<HasaLab.Hub.Judging.EvaluationService, HasaLab.Hub.Judging.EvaluationProgress>(
                e => e.ProgressAsync(teacher.TeacherId, _sessionId)), busy: false))
            return;
        var keep = SelectedEvaluation?.Row.AiEvaluationId;
        Evaluations.Clear();
        foreach (var r in progress!.Rows)
            Evaluations.Add(new EvalRowView(r, r.StudentName, r.ProblemCode, StatusText(r.Status),
                r.QualityPoints is { } q && r.QualityMax is { } m ? $"{q:0.#} / {m:0.#}" : "", r.Note, r.Status == AiEvaluationStatus.Drafted));
        var p = progress;
        EvalProgress = p.Rows.Count == 0
            ? "Nothing evaluated yet. HASA Mentor scores each student's final submission per problem against the problem's rubric (fill-in problems aren't evaluated)."
            : $"{p.Drafted} ready · {p.Queued + p.Running} in the queue" + (p.Running > 0 ? " (one being evaluated now)" : "") +
              (p.Deferred > 0 ? $" · {p.Deferred} waiting for an AI" : "") + (p.NeedsReview > 0 ? $" · {p.NeedsReview} need you" : "") + (p.Failed > 0 ? $" · {p.Failed} failed" : "") +
              ". Drafts only: students see nothing until you return their work.";
        SelectedEvaluation = Evaluations.FirstOrDefault(e => e.Row.AiEvaluationId == keep);
    }

    private static string StatusText(AiEvaluationStatus status) => status switch
    {
        AiEvaluationStatus.Queued => "In the queue",
        AiEvaluationStatus.Running => "Evaluating…",
        AiEvaluationStatus.Drafted => "Ready",
        AiEvaluationStatus.Deferred => "Waiting for an AI",
        AiEvaluationStatus.NeedsManualReview => "Needs you",
        _ => "Failed",
    };

    [RelayCommand]
    private async Task EvaluateAllAsync()
    {
        if (_sessionId == 0) return;
        var count = 0;
        if (await RunAsync(async () => count = await host.RunAsync<HasaLab.Hub.Judging.EvaluationService, int>(e => e.QueueAsync(teacher.TeacherId, _sessionId)), busy: false))
        {
            Notice = count == 0 ? "Everything is already evaluated or in the queue." : $"{count} submission{(count == 1 ? "" : "s")} added to the AI queue.";
            await LoadEvaluationsAsync();
        }
    }

    [RelayCommand]
    private async Task RegenerateAsync()
    {
        if (SelectedEvaluation is not { } row) return;
        if (await RunAsync(() => host.RunAsync<HasaLab.Hub.Judging.EvaluationService, int>(e => e.QueueAsync(teacher.TeacherId, _sessionId, [row.Row.SessionStudentId], regenerate: true)), busy: false))
        {
            Notice = $"{row.Student}'s evaluations will be written again.";
            await LoadEvaluationsAsync();
        }
    }

    partial void OnSelectedEvaluationChanged(EvalRowView? value)
    {
        EvalCriteria.Clear();
        EvalStrengths.Clear();
        EvalImprovements.Clear();
        EvalLineComments.Clear();
        EvalSummary = null;
        EvalCode.Text = "";
        if (value is not { IsDone: true }) return;
        _ = RunAsync(async () =>
        {
            var d = await host.RunAsync<HasaLab.Hub.Judging.EvaluationService, HasaLab.Hub.Judging.EvaluationDetail>(e => e.DetailAsync(teacher.TeacherId, value.Row.AiEvaluationId));
            EvalHeader = $"{d.Row.StudentName} · {d.Row.ProblemCode} · {d.LanguageName} · quality {d.Row.QualityPoints:0.#} / {d.Row.QualityMax:0.#} · {d.ModelId}";
            EvalSummary = d.Summary;
            foreach (var c in d.Criteria) EvalCriteria.Add(new EvalCriterionView(c.Criterion, $"{c.Score:0.#} / {c.Max}", c.Justification));
            foreach (var s in d.Strengths) EvalStrengths.Add("✓ " + s);
            foreach (var i in d.Improvements) EvalImprovements.Add((i.Line is { } l ? $"Line {l}: " : "") + $"{i.Title}. {i.Explanation}" + (i.ExampleSnippet is { } snip ? $"\n    {snip.Replace("\n", "\n    ")}" : ""));
            foreach (var l in d.LineComments) EvalLineComments.Add($"Line {l.StartLine}{(l.EndLine > l.StartLine ? "–" + l.EndLine : "")} · {l.Severity}: {l.Comment}");
            EvalHighlighting = HasaLab.Student.Editor.EditorHighlighting.For(LanguageInfo.All.First(x => x.Name == d.LanguageName), theme.IsDark);
            EvalCode.Text = d.Code;
        }, busy: false);
    }

    // ── Problems (FR-T-21) ───────────────────────────────────────────────────────────────

    public ObservableCollection<ProblemStatView> ProblemStats { get; } = [];

    private void ShowStats(IReadOnlyList<ProblemStats> stats)
    {
        _stats = stats;
        ProblemStats.Clear();
        foreach (var s in stats)
            ProblemStats.Add(new ProblemStatView(s.Code, s.Title,
                $"{s.Solved} of {s.Joined} ({s.SolveRate:0%})",
                $"{s.Attempted} submitted",
                s.Attempted == 0 ? "—" : s.AverageAttempts.ToString("0.#"),
                s.MostCommonVerdict is { } v ? $"{VerdictText.Of(v)} ({s.Verdicts[v]})" : "—",
                s.MedianMinutesToSolve is { } m ? $"{m:0} min" : "—",
                s.Languages.Count == 0 ? "—" : string.Join("  ·  ", s.Languages.Select(l => $"{LanguageInfo.Get(l.Language).Name} {l.Accepted}/{l.Submissions} ({l.SuccessRate:0%})")),
                s.SolveRate));
    }

    // ── Similarity (FR-T-22) ──────────────────────────────────────────────────────────────

    private bool _similarityLoaded;

    public IReadOnlyList<Choice<double>> Thresholds { get; } =
        [new(0.70, "70% or more"), new(0.80, "80% or more"), new(0.85, "85% or more"), new(0.90, "90% or more"), new(0.95, "95% or more")];

    [ObservableProperty] public partial Choice<double>? Threshold { get; set; }
    [ObservableProperty] public partial string SimilarityNote { get; set; } = "";
    public ObservableCollection<SimilarPairView> SimilarPairs { get; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasComparison))] public partial SimilarPairView? SelectedPair { get; set; }
    public bool HasComparison => SelectedPair is not null;
    public ICSharpCode.AvalonEdit.Document.TextDocument FirstCode { get; } = new();
    public ICSharpCode.AvalonEdit.Document.TextDocument SecondCode { get; } = new();
    [ObservableProperty] public partial ICSharpCode.AvalonEdit.Highlighting.IHighlightingDefinition? CompareHighlighting { get; set; }

    partial void OnThresholdChanged(Choice<double>? value)
    {
        if (value is not null && _sessionId != 0 && _similarityLoaded) _ = CheckSimilarityAsync();
    }

    [RelayCommand]
    private async Task CheckSimilarityAsync()
    {
        if (_sessionId == 0) return;
        var threshold = (Threshold ??= Thresholds[2]).Value;
        SimilarityReport? report = null;
        if (!await RunAsync(async () => report = await host.RunAsync<AnalyticsService, SimilarityReport>(a => a.SimilarityAsync(teacher.TeacherId, _sessionId, threshold)), busy: false))
            return;
        _similarityLoaded = true;
        SelectedPair = null;
        SimilarPairs.Clear();
        foreach (var p in report!.Pairs)
            SimilarPairs.Add(new SimilarPairView(p, p.ProblemCode, LanguageInfo.Get(p.Language).Name, $"{p.Similarity:0%}",
                $"{p.First.Name} ({p.First.StudentNumber})", $"{p.Second.Name} ({p.Second.StudentNumber})",
                $"{Local(p.First.SubmittedAt):h:mm tt} → {Local(p.Second.SubmittedAt):h:mm tt}"));
        SimilarityNote = report.Pairs.Count == 0
            ? $"No pairs of Accepted programs are {threshold:0%} alike or more. {report.Compared} compared" + (report.TooShort > 0 ? $"; {report.TooShort} too short to judge." : ".")
            : $"{report.Pairs.Count} pair{(report.Pairs.Count == 1 ? "" : "s")} {threshold:0%} alike or more, out of {report.Compared} Accepted programs" +
              (report.TooShort > 0 ? $" ({report.TooShort} too short to judge)" : "") + ". A flag is a reason to look, not proof: the earlier one is listed first.";
    }

    partial void OnSelectedPairChanged(SimilarPairView? value)
    {
        if (value is null) return;
        _ = RunAsync(async () =>
        {
            var p = value.Pair;
            CompareHighlighting = HasaLab.Student.Editor.EditorHighlighting.For(LanguageInfo.Get(p.Language), theme.IsDark);
            FirstCode.Text = await host.RunAsync<AnalyticsService, string>(a => a.SubmissionCodeAsync(teacher.TeacherId, _sessionId, p.First.SubmissionId));
            SecondCode.Text = await host.RunAsync<AnalyticsService, string>(a => a.SubmissionCodeAsync(teacher.TeacherId, _sessionId, p.Second.SubmissionId));
        }, busy: false);
    }

    // ── Playback (FR-T-20) ────────────────────────────────────────────────────────────────

    public ObservableCollection<PlaybackStudent> PlaybackStudents { get; } = [];
    public ObservableCollection<PlaybackProblem> PlaybackProblems { get; } = [];
    public ICSharpCode.AvalonEdit.Document.TextDocument PlaybackCode { get; } = new();

    [ObservableProperty] public partial PlaybackStudent? PlaybackStudentChoice { get; set; }
    [ObservableProperty] public partial PlaybackProblem? PlaybackProblemChoice { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PlaybackPosition))] public partial int PlaybackIndex { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PlaybackPosition), nameof(HasPlayback))] public partial int PlaybackLast { get; set; } = -1;
    [ObservableProperty] public partial string PlaybackLabel { get; set; } = "";
    [ObservableProperty] public partial bool PlaybackIsSubmission { get; set; }
    [ObservableProperty] public partial bool PlaybackPassed { get; set; }
    [ObservableProperty] public partial ICSharpCode.AvalonEdit.Highlighting.IHighlightingDefinition? PlaybackHighlighting { get; set; }
    [ObservableProperty] public partial string PlaybackNote { get; set; } = "";

    public bool HasPlayback => PlaybackLast >= 0;
    public string PlaybackPosition => PlaybackLast < 0 ? "" : $"{PlaybackIndex + 1} of {PlaybackLast + 1}";

    private async Task LoadPlaybackStudentsAsync()
    {
        if (_sessionId == 0) return;
        IReadOnlyList<(int SessionStudentId, string StudentNumber, string Name)> students = [];
        if (!await RunAsync(async () => students = await host.RunAsync<AnalyticsService, IReadOnlyList<(int, string, string)>>(a => a.StudentsAsync(teacher.TeacherId, _sessionId)), busy: false))
            return;
        PlaybackStudents.Clear();
        foreach (var s in students) PlaybackStudents.Add(new PlaybackStudent(s.SessionStudentId, $"{s.Name} ({s.StudentNumber})"));
        PlaybackNote = PlaybackStudents.Count == 0 ? "Nobody joined this session." : "Pick a student and a problem, then step through their code over time.";
    }

    partial void OnPlaybackStudentChoiceChanged(PlaybackStudent? value)
    {
        PlaybackProblems.Clear();
        ClearPlayback();
        if (value is null) return;
        _ = RunAsync(async () =>
        {
            var timeline = await host.RunAsync<AnalyticsService, StudentTimeline>(a => a.TimelineAsync(teacher.TeacherId, _sessionId, value.SessionStudentId));
            foreach (var (problemId, events) in timeline.Problems)
            {
                var problem = _book?.Problems.FirstOrDefault(p => p.ProblemId == problemId);
                var submissions = events.Count(e => e.IsSubmission);
                PlaybackProblems.Add(new PlaybackProblem(problemId,
                    $"{problem?.Code} {problem?.Title} · {events.Count - submissions} snapshots, {submissions} submissions".Trim(), events));
            }
            PlaybackProblemChoice = PlaybackProblems.FirstOrDefault();
            PlaybackNote = PlaybackProblems.Count == 0 ? "No code was saved for this student (snapshots start once they type in a session)." : "";
        }, busy: false);
    }

    partial void OnPlaybackProblemChoiceChanged(PlaybackProblem? value)
    {
        ClearPlayback();
        if (value is null || value.Events.Count == 0) return;
        PlaybackLast = value.Events.Count - 1;
        PlaybackIndex = PlaybackLast;   // start at the end: the final state
        ShowPlaybackEvent();
    }

    partial void OnPlaybackIndexChanged(int value) => ShowPlaybackEvent();

    [RelayCommand]
    private void PlaybackStep(string? direction)
    {
        if (PlaybackLast < 0) return;
        PlaybackIndex = direction switch
        {
            "first" => 0,
            "prev" => Math.Max(0, PlaybackIndex - 1),
            "next" => Math.Min(PlaybackLast, PlaybackIndex + 1),
            "last" => PlaybackLast,
            "submission" => NextSubmission(),
            _ => PlaybackIndex,
        };
    }

    private int NextSubmission()
    {
        if (PlaybackProblemChoice is not { } problem) return PlaybackIndex;
        for (var i = PlaybackIndex + 1; i <= PlaybackLast; i++) if (problem.Events[i].IsSubmission) return i;
        return PlaybackIndex;
    }

    private void ShowPlaybackEvent()
    {
        if (PlaybackProblemChoice is not { } problem || PlaybackIndex < 0 || PlaybackIndex >= problem.Events.Count) return;
        var e = problem.Events[PlaybackIndex];
        PlaybackHighlighting = HasaLab.Student.Editor.EditorHighlighting.For(LanguageInfo.Get(e.Language), theme.IsDark);
        PlaybackCode.Text = e.Code;
        PlaybackIsSubmission = e.IsSubmission;
        PlaybackPassed = e.Verdict == Verdict.Accepted;
        var start = _book?.Session.StartedAt is { } s ? $" · {(e.At - s).TotalMinutes:0} min into the session" : "";
        PlaybackLabel = e.IsSubmission
            ? $"Submission · {VerdictText.Of(e.Verdict ?? Verdict.Pending)} · {e.Score:0.##} pts · {Local(e.At):h:mm:ss tt}{start} · {LanguageInfo.Get(e.Language).Name}"
            : $"Snapshot · {Local(e.At):h:mm:ss tt}{start} · {LanguageInfo.Get(e.Language).Name}";
    }

    private void ClearPlayback()
    {
        PlaybackLast = -1;
        PlaybackIndex = 0;
        PlaybackCode.Text = "";
        PlaybackLabel = "";
    }

    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    // ── Export (FR-T-23) ──────────────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (_book is null) return;
        if (PickSaveFile?.Invoke(ExportName() + ".xlsx") is not { } path) return;
        var book = _book;
        var stats = _stats;
        var ok = await RunAsync(async () =>
        {
            var similarity = await host.RunAsync<AnalyticsService, SimilarityReport>(a => a.SimilarityAsync(teacher.TeacherId, book.Session.LabSessionId, (Threshold ?? Thresholds[2]).Value));
            await Task.Run(() =>
            {
                using var file = File.Create(path);
                GradebookExcel.Write(book, stats, similarity, file);
            });
        });
        if (ok) Notice = $"Saved {Path.GetFileName(path)} (gradebook, problems and similarity sheets).";
    }

    private string ExportName()
    {
        var name = $"{_book!.Session.ActivityTitle} {_book.Session.SectionCode} {(_book.Session.StartedAt ?? DateTime.UtcNow).ToLocalTime():yyyy-MM-dd}";
        foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '-');
        return name;
    }

    /// <summary>Asks the window where to save (returns a path, or null).</summary>
    public Func<string, string?>? PickSaveFile { get; set; }

    public ObservableCollection<SessionItem> Sessions { get; } = [];
    public ObservableCollection<string> Columns { get; } = [];
    public ObservableCollection<GradeRowView> Rows { get; } = [];

    [ObservableProperty] public partial SessionItem? SelectedSession { get; set; }
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial string TotalHeader { get; set; } = "Total";
    [ObservableProperty] public partial bool HasBook { get; set; }

    partial void OnSelectedSessionChanged(SessionItem? value)
    {
        if (value is not null) _ = OpenAsync(value.Session.LabSessionId);
    }

    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var keep = SelectedSession?.Session.LabSessionId;
            var list = await host.RunAsync<GradebookService, List<SessionSummary>>(g => g.ListSessionsAsync(teacher.TeacherId));
            Sessions.Clear();
            foreach (var s in list) Sessions.Add(new SessionItem(s));
            SelectedSession = Sessions.FirstOrDefault(s => s.Session.LabSessionId == keep) ?? Sessions.FirstOrDefault();
            if (SelectedSession is { } same && same.Session.LabSessionId == keep) await OpenAsync(same.Session.LabSessionId);
        });
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    private async Task OpenAsync(int labSessionId)
    {
        Gradebook? book = null;
        if (!await RunAsync(async () => book = await host.RunAsync<GradebookService, Gradebook>(g => g.GetAsync(teacher.TeacherId, labSessionId)), busy: false))
            return;
        _book = book!;
        _sessionId = labSessionId;
        _similarityLoaded = false;
        SimilarPairs.Clear();
        SelectedPair = null;
        SimilarityNote = "";
        PlaybackStudents.Clear();
        PlaybackProblems.Clear();
        ClearPlayback();
        Evaluations.Clear();
        SelectedEvaluation = null;
        IReadOnlyList<ProblemStats> stats = [];
        if (await RunAsync(async () => stats = await host.RunAsync<AnalyticsService, IReadOnlyList<ProblemStats>>(a => a.ProblemStatsAsync(teacher.TeacherId, labSessionId)), busy: false))
            ShowStats(stats);
        if (Tab == 2) await CheckSimilarityAsync();
        if (Tab == 3) await LoadPlaybackStudentsAsync();
        if (Tab == 4) await LoadEvaluationsAsync();
        Columns.Clear();
        foreach (var p in book!.Problems) Columns.Add($"{p.Code} · {p.Points:0.##} pts");
        TotalHeader = $"Total / {book.MaxTotal:0.##}";
        Rows.Clear();
        foreach (var row in book.Rows)
        {
            var cells = row.Cells.Select((c, i) => new GradeCellView(
                c.BestScore is { } s ? s.ToString("0.##") : "—",
                c.Attempts == 0 ? "" : $"{c.Attempts} attempt{(c.Attempts == 1 ? "" : "s")}" + (c.Language is { } l ? $" · {LanguageInfo.Get(l).Name}" : ""),
                c.Solved, c.BestScore is null,
                $"{book.Problems[i].Code} {book.Problems[i].Title}" + (c.FirstAcceptedAt is { } t ? $" · first Accepted {DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime():h:mm tt}" : ""))).ToList();
            Rows.Add(new GradeRowView(row.StudentNumber, row.Name, row.Joined, cells, row.Total.ToString("0.##")));
        }
        var joined = book.Rows.Where(r => r.Joined).ToList();
        Summary = joined.Count == 0
            ? $"{book.Rows.Count} students · nobody joined"
            : $"{joined.Count} of {book.Rows.Count} joined · average {joined.Average(r => r.Total):0.##} / {book.MaxTotal:0.##} · " +
              string.Join(" · ", book.Problems.Select((p, i) => $"{p.Code} solved by {joined.Count(r => r.Cells[i].Solved)}"));
        HasBook = true;
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        if (_book is null) return;
        if (PickSaveFile?.Invoke(ExportName() + ".csv") is not { } path) return;
        if (await RunAsync(() => File.WriteAllTextAsync(path, _book.ToCsv(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))))   // BOM: Excel reads UTF-8 names
            Notice = $"Saved {Path.GetFileName(path)}.";
    }
}
