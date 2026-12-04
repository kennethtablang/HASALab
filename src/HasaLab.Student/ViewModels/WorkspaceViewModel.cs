using System.Collections.ObjectModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Models;
using HasaLab.Judge;
using HasaLab.Judge.Assembly;
using HasaLab.Judge.Diagnostics;
using HasaLab.Mentor;
using HasaLab.Protocol;
using HasaLab.Student.Editor;
using HasaLab.Student.Models;
using HasaLab.Student.Services;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

namespace HasaLab.Student.ViewModels;

public sealed record LanguageOption(LanguageInfo Info, bool IsAvailable)
{
    public string Display => IsAvailable ? Info.Name : $"{Info.Name} (not installed)";
    public override string ToString() => Display;   // what the ComboBox shows
}

public sealed record SampleCaseViewModel(int Number, string Input, string Expected)
{
    public string Label => $"Case {Number}";
}

public sealed record CaseResultViewModel(
    string Label,
    bool? Passed,
    string Verdict,
    string Input,
    string Output,
    string? Expected,
    string Stderr,
    long RuntimeMs)
{
    public bool IsCustom => Expected is null;
}

/// <summary>One test of an official verdict (FR-S-09). Hidden tests have no input or output, only pass/fail.</summary>
public sealed record TestVerdictViewModel(string Label, bool IsSample, bool Passed, string Verdict, long RuntimeMs,
    string? Input, string? Expected, string? Output, string? Stderr);

/// <summary>One line of the submission history: when, verdict, score.</summary>
public sealed record SubmissionRowViewModel(long SubmissionId, string Time, string Verdict, bool Passed, string Score);

/// <summary>One finding of HASA Mentor, as listed in the Mentor tab.</summary>
public sealed record MentorIssueViewModel(int Line, int EndLine, MarkerSeverity Severity, string Title, string Explanation, string Hint)
{
    public string LineLabel => EndLine > Line ? $"Lines {Line}–{EndLine}" : $"Line {Line}";
    public string SeverityName => Severity switch
    {
        MarkerSeverity.Error => "Mistake",
        MarkerSeverity.Warning => "Possible bug",
        _ => "Tip",
    };
    public Brush SeverityBrush => MarkerColors.Brush(Severity);
    public bool HasHint => !string.IsNullOrWhiteSpace(Hint);
}

/// <summary>
/// The LeetCode-style workspace (§4.1) for one problem: language picker, editor, ▶ Run against the sample
/// cases with the built-in compiler, and the result panel. Compile and runtime errors are marked on the lines
/// they point at, and ✦ Find my mistakes asks HASA Mentor (AI) where the code goes wrong. Runs are local
/// and never count as submissions.
/// </summary>
public sealed partial class WorkspaceViewModel : ObservableObject
{
    private readonly JudgeEngine _engine;
    private readonly ThemeService _theme;
    private readonly MentorRouter _mentor;
    private readonly ProgressStore _progress;
    private readonly CodeDraftStore _drafts;
    private readonly Dictionary<LanguageId, TextDocument> _documents = [];
    private readonly Dictionary<LanguageId, BlankRegions> _blankRegions = [];
    private readonly HashSet<LanguageId> _unsaved = [];
    private LastRun? _lastRun;
    private CancellationTokenSource? _mentorCts;

    private readonly Func<SubmitRequest, Task<SubmitReceipt>>? _submit;
    private long? _awaitedSubmission;

    private sealed record LastRun(LanguageId Language, string Code, JudgeResult Result, IReadOnlyList<TestCaseSpec> Tests);

    public WorkspaceViewModel(JudgeEngine engine, ThemeService theme, ProblemModel problem, MentorRouter mentor,
        ProgressStore progress, CodeDraftStore drafts, bool isGradedSession = false,
        Func<SubmitRequest, Task<SubmitReceipt>>? submit = null, decimal points = 0)
    {
        IsGradedSession = isGradedSession;
        _submit = submit;
        Points = points;
        _drafts = drafts;
        _engine = engine;
        _theme = theme;
        _mentor = mentor;
        _progress = progress;
        Problem = problem;
        _theme.ThemeChanged += _ => Highlighting = EditorHighlighting.For(SelectedLanguage.Info, _theme.IsDark);

        var available = engine.Runners.AvailableLanguages.ToHashSet();
        Languages = LanguageInfo.All
            .Where(l => problem.StarterCode.ContainsKey(l.Id))
            .Select(l => new LanguageOption(l, available.Contains(l.Id)))
            .ToList();

        Samples = problem.Samples
            .Select((s, i) => new SampleCaseViewModel(i + 1, s.Input.TrimEnd(), s.ExpectedOutput))
            .ToList();
        SelectedSample = Samples.FirstOrDefault();
        CustomInput = problem.Samples.FirstOrDefault()?.Input.TrimEnd() ?? "";

        var lastEdited = drafts.LastEditedLanguage(problem.Id);
        SelectedLanguage = Languages.FirstOrDefault(l => l.Info.Id == lastEdited && l.IsAvailable)
                           ?? Languages.FirstOrDefault(l => l.Info.Id == PreferredLanguage && l.IsAvailable)
                           ?? Languages.FirstOrDefault(l => l.Info.Id == LanguageId.Java && l.IsAvailable)
                           ?? Languages.FirstOrDefault(l => l.IsAvailable)
                           ?? Languages[0];
    }

    // ── Live session hooks (FR-T-12, FR-S-14, §8.2 paste policy) ──────────────────────────────

    /// <summary>The code changed, or another language was picked (the shell debounces and sends it to the teacher).</summary>
    public event Action? CodeEdited;

    /// <summary>A local Run finished (the shell mirrors it to the teacher in a session).</summary>
    public event Action<RunMirror>? RunFinished;

    /// <summary>Session policy: pasting text copied outside HASA Student is blocked (§8.2).</summary>
    public bool BlockExternalPaste { get; set; }

    private void OnEdited(LanguageId language)
    {
        _unsaved.Add(language);
        CodeEdited?.Invoke();
    }

    /// <summary>What's on screen, for the teacher's live view.</summary>
    public CodeUpdate CurrentCode() => new(Problem.Id, SelectedLanguage.Info.Id, Document.Text);

    /// <summary>
    /// The code to hand in when the Hub asks for it (FR-S-14): the selected language's code, or null when the student
    /// hasn't written anything (still the starter code, or every blank empty).
    /// </summary>
    public SubmitRequest? FinalSubmission()
    {
        var language = SelectedLanguage.Info.Id;
        if (Blanks is { } blanks)
            return blanks.AllEmpty ? null : new SubmitRequest(Problem.Id, language, Document.Text, blanks.Answers());
        var code = Document.Text;
        return string.IsNullOrWhiteSpace(code) || code == Problem.StarterCode[language] ? null : new SubmitRequest(Problem.Id, language, code);
    }

    /// <summary>A problem's saved draft as a final submission, for problems not opened since HASA Student started.</summary>
    public static SubmitRequest? FinalSubmissionFromDraft(ProblemModel problem, CodeDraftStore drafts)
    {
        if (drafts.LastEditedLanguage(problem.Id) is not { } language || !problem.StarterCode.ContainsKey(language)) return null;
        var draft = drafts.Load(problem.Id, language);
        if (string.IsNullOrWhiteSpace(draft)) return null;
        if (problem.TemplateFor(language) is { } template)
        {
            var answers = SourceAssembler.ParseAnswers(draft);
            return answers is null || answers.Values.All(string.IsNullOrWhiteSpace) ? null
                : new SubmitRequest(problem.Id, language, SourceAssembler.FillBlanks(template, answers), answers);
        }
        return draft == problem.StarterCode[language] ? null : new SubmitRequest(problem.Id, language, draft);
    }

    /// <summary>A submission sent for the student by a forced or time-up final submit: show it as judging.</summary>
    public void FinalSubmitted(SubmitReceipt receipt)
    {
        _awaitedSubmission = receipt.SubmissionId;
        IsSubmitting = true;
        SubmitError = null;
        SubmissionStatus = "Submitted for you · judging…";
    }

    /// <summary>The language the student last picked; new problems open in it when they offer it.</summary>
    public static LanguageId? PreferredLanguage { get; set; }

    public ProblemModel Problem { get; }
    public string DifficultyName => Difficulties.Name(Problem.Difficulty);
    public string DifficultyColor => Difficulties.ColorHex(Problem.Difficulty);
    public string TopicLabel => string.IsNullOrEmpty(Problem.TopicTitle) ? Problem.TopicCode : $"{Problem.TopicCode} · {Problem.TopicTitle}";
    public string HarnessNote => "Write the classes/functions described. A hidden test program uses them; you don't write main or read input.";

    public IReadOnlyList<LanguageOption> Languages { get; }
    public IReadOnlyList<SampleCaseViewModel> Samples { get; }

    /// <summary>Compile/runtime errors and Mentor findings drawn in the editor.</summary>
    public ObservableCollection<CodeMarker> Markers { get; } = [];

    /// <summary>Raised when a line number is clicked; the view moves the caret.</summary>
    public event Action<int>? GoToLineRequested;

    [ObservableProperty] public partial LanguageOption SelectedLanguage { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EditorDocument))] public partial TextDocument Document { get; set; } = new();

    // ── Privacy Shield (§10) ─────────────────────────────────────────────────────────────

    private readonly TextDocument _hiddenDocument = new();

    /// <summary>
    /// What the editor shows: the code, or an empty document while the code is hidden. The code isn't blurred or
    /// covered but gone from the window, so it can't be read at an angle or with UI Automation.
    /// </summary>
    public TextDocument EditorDocument => IsCodeHidden ? _hiddenDocument : Document;

    /// <summary>Why this problem is shielded for the rest of the session ("solved", "submitted", "samples"), or null.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsSolvedShield), nameof(IsCodeHidden), nameof(EditorDocument), nameof(ShieldTitle))]
    public partial string? ShieldReason { get; set; }

    /// <summary>Hidden for a moment: idle or F12 (§10.1 add-ons); hold-to-reveal brings it back.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCodeHidden), nameof(EditorDocument))]
    public partial bool IsTemporarilyHidden { get; set; }

    [ObservableProperty] public partial string? ShieldScore { get; set; }

    public bool IsSolvedShield => ShieldReason is not null;
    public bool IsCodeHidden => IsSolvedShield || IsTemporarilyHidden;

    public string ShieldTitle => ShieldReason switch
    {
        "solved" => $"✅ Problem {Problem.SortOrder} solved",
        "submitted" => $"📨 Problem {Problem.SortOrder} submitted",
        "samples" => $"✅ Problem {Problem.SortOrder} passes the samples",
        _ => "",
    };

    /// <summary>Shields this problem for the rest of the session.</summary>
    public void Shield(string reason, string? score)
    {
        ShieldScore = score;
        ShieldReason = reason;
    }

    /// <summary>The teacher revealed it (§10.2).</summary>
    public void Unshield() => ShieldReason = null;

    partial void OnShieldReasonChanged(string? value) => OnHiddenChanged();
    partial void OnIsTemporarilyHiddenChanged(bool value) => OnHiddenChanged();

    private void OnHiddenChanged()
    {
        RunCommand.NotifyCanExecuteChanged();
        SubmitCommand.NotifyCanExecuteChanged();
        if (IsCodeHidden) Markers.Clear();
    }

    /// <summary>A submission went out (the shield's "On Submit" trigger).</summary>
    public event Action<SubmitReceipt>? Submitted;
    [ObservableProperty] public partial IHighlightingDefinition? Highlighting { get; set; }

    /// <summary>
    /// Fill-in-the-blank problem (§6.2): the current language's blanks. The view makes the rest of the code read-only,
    /// draws the blanks and moves between them with Tab. Null for problems where the student writes the code.
    /// </summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsFillIn))] public partial BlankRegions? Blanks { get; set; }

    public bool IsFillIn => Blanks is not null;

    /// <summary>"Blank 2 of 3 · hint…" while the caret is in a blank; how fill-in works otherwise.</summary>
    [ObservableProperty] public partial string BlankStatus { get; set; } = "";

    /// <summary>The view reports caret moves, so <see cref="BlankStatus"/> can show the current blank and its hint.</summary>
    public void CaretMoved(int offset)
    {
        if (Blanks is not { } blanks) return;
        BlankStatus = blanks.At(offset) is { } blank
            ? $"Blank {blank.No} of {blanks.Blanks.Count}" + (blank.Hint is { Length: > 0 } hint ? $" · {hint}" : "")
            : $"Fill in the {blanks.Blanks.Count} blank{(blanks.Blanks.Count == 1 ? "" : "s")}: the rest of the code is locked. Tab jumps to the next blank.";
    }

    // Runs before the view hears of the change, so the view's caret placement (in the first blank) has the last word.
    partial void OnBlanksChanged(BlankRegions? value) => CaretMoved(-1);

    /// <summary>Autosave state shown beside the editor: "Saved 6:52 PM", "Restored your saved code", …</summary>
    [ObservableProperty] public partial string SaveStatus { get; set; } = "";

    [ObservableProperty] public partial SampleCaseViewModel? SelectedSample { get; set; }
    [ObservableProperty] public partial bool UseCustomInput { get; set; }
    [ObservableProperty] public partial string CustomInput { get; set; }

    /// <summary>0 = Testcase tab, 1 = Test Result tab, 2 = Mentor tab, 3 = Submissions tab (sessions only).</summary>
    [ObservableProperty] public partial int SelectedBottomTab { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RunCommand)), NotifyCanExecuteChangedFor(nameof(FindMistakesCommand))]
    public partial bool IsRunning { get; set; }

    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial string ResultTitle { get; set; } = "";
    [ObservableProperty] public partial bool ResultPassed { get; set; }
    [ObservableProperty] public partial string ResultSummary { get; set; } = "";
    [ObservableProperty] public partial bool HasCompileError { get; set; }
    [ObservableProperty] public partial CaseResultViewModel? SelectedCaseResult { get; set; }

    public ObservableCollection<CaseResultViewModel> CaseResults { get; } = [];
    public ObservableCollection<CompilerMessage> CompileMessages { get; } = [];

    // ── HASA Mentor ────────────────────────────────────────────────────────────

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(FindMistakesCommand))]
    public partial bool IsMentorBusy { get; set; }

    [ObservableProperty] public partial bool HasMentorResult { get; set; }
    [ObservableProperty] public partial string MentorStatus { get; set; } = "";
    [ObservableProperty] public partial string? MentorSummary { get; set; }
    [ObservableProperty] public partial string? MentorError { get; set; }
    [ObservableProperty] public partial string? MentorProvider { get; set; }
    public ObservableCollection<MentorIssueViewModel> MentorIssues { get; } = [];

    /// <summary>A live session's problem: AI hints are off ("never during an exam", §13.7.6).</summary>
    public bool IsGradedSession { get; }

    public string MentorEmptyTitle => IsGradedSession ? "AI hints are off during a session." : "Stuck? Press Find my mistakes.";
    public string MentorEmptyText => IsGradedSession
        ? "Find my mistakes is for practice. Use ▶ Run: compiler and runtime errors are still marked on their lines."
        : "Your code is run on the samples, errors are marked on their lines, and HASA Mentor explains where the code goes wrong. You get hints, not answers.";
    public string SubmitToolTip => IsGradedSession
        ? "Send your code to be graded on every test, including hidden ones. Your best score counts."
        : "Submit is available during a session with HASA Hub";

    // ── Submit and the official verdict (FR-S-09) ─────────────────────────────

    /// <summary>The problem's points in this activity (0 in practice).</summary>
    public decimal Points { get; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial bool IsSubmitting { get; set; }

    /// <summary>"Judging… (2 ahead of you)", or the latest verdict; shown in the action bar.</summary>
    [ObservableProperty] public partial string? SubmissionStatus { get; set; }
    [ObservableProperty] public partial string? SubmitError { get; set; }

    [ObservableProperty] public partial bool HasVerdict { get; set; }
    [ObservableProperty] public partial string VerdictTitle { get; set; } = "";
    [ObservableProperty] public partial bool VerdictPassed { get; set; }
    [ObservableProperty] public partial string VerdictSummary { get; set; } = "";
    [ObservableProperty] public partial string? VerdictCompileOutput { get; set; }
    [ObservableProperty] public partial TestVerdictViewModel? SelectedVerdictTest { get; set; }
    [ObservableProperty] public partial string BestLabel { get; set; } = "";

    public ObservableCollection<TestVerdictViewModel> VerdictTests { get; } = [];
    public ObservableCollection<SubmissionRowViewModel> SubmissionHistory { get; } = [];

    /// <summary>Submissions made before this PC opened the problem (from the Hub's standings).</summary>
    private int _earlierAttempts;
    private decimal _bestScore;

    private bool CanSubmit() => _submit is not null && !IsSubmitting && !IsCodeHidden;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private async Task SubmitAsync()
    {
        if (_submit is null) return;
        var code = Document.Text;
        var blanks = Blanks;
        if (blanks is not null ? blanks.AllEmpty : string.IsNullOrWhiteSpace(code))
        {
            SubmitError = blanks is not null ? "Fill in the blanks, then submit." : "There's no code to submit.";
            SelectedBottomTab = 3;
            return;
        }
        SaveDrafts();
        IsSubmitting = true;
        SubmitError = null;
        SubmissionStatus = "Sending…";
        SelectedBottomTab = 3;
        try
        {
            var receipt = await _submit(new SubmitRequest(Problem.Id, SelectedLanguage.Info.Id, code, blanks?.Answers()));
            _awaitedSubmission = receipt.SubmissionId;
            SubmissionStatus = receipt.QueuePosition > 0 ? $"Judging… ({receipt.QueuePosition} ahead of you)" : "Judging…";
            Submitted?.Invoke(receipt);
        }
        catch (HubClientException e)
        {
            IsSubmitting = false;
            SubmissionStatus = null;
            SubmitError = e.Message;
        }
    }

    /// <summary>Earlier results for this problem (after joining or rejoining). A pending submission keeps "Judging…".</summary>
    public void ApplyStanding(ProblemStanding standing)
    {
        _earlierAttempts = Math.Max(_earlierAttempts, standing.Attempts - SubmissionHistory.Count);
        _bestScore = Math.Max(_bestScore, standing.BestScore);
        if (standing.PendingSubmissionId is { } pending)
        {
            _awaitedSubmission = pending;
            IsSubmitting = true;
            SubmissionStatus = "Judging…";
        }
        UpdateBestLabel();
    }

    /// <summary>Shows an official verdict (VerdictReady, or fetched after a reconnect).</summary>
    public void ShowVerdict(VerdictReport report)
    {
        if (SubmissionHistory.Any(h => h.SubmissionId == report.SubmissionId)) return;
        if (_awaitedSubmission is null || report.SubmissionId >= _awaitedSubmission)
        {
            IsSubmitting = false;
            _awaitedSubmission = null;
        }

        var passed = report.Verdict == Verdict.Accepted;
        var score = $"{report.Score:0.##} / {report.Points:0.##}";
        SubmissionHistory.Insert(0, new SubmissionRowViewModel(report.SubmissionId, report.SubmittedAt.ToLocalTime().ToString("h:mm:ss tt"),
            VerdictName(report.Verdict), passed, score));
        _bestScore = Math.Max(_bestScore, report.Score);
        UpdateBestLabel();

        // The newest submission is the one shown in detail.
        if (SubmissionHistory[0].SubmissionId != report.SubmissionId) return;
        HasVerdict = true;
        VerdictPassed = passed;
        VerdictTitle = VerdictName(report.Verdict);
        VerdictCompileOutput = report.Verdict is Verdict.CompileError or Verdict.SystemError or Verdict.BlankRuleFailed ? report.CompileOutput ?? "" : null;
        VerdictSummary = report.Verdict == Verdict.SystemError
            ? "The judge couldn't run your code. This isn't your fault and isn't scored; tell your instructor."
            : report.Verdict == Verdict.BlankRuleFailed
            ? $"An answer isn't in the form this problem asks for, so the tests weren't run · {score} points"
            : $"{report.PassedCount} of {report.TotalCount} tests passed · {score} points" +
              (report.MaxRuntimeMs > 0 ? $" · slowest {report.MaxRuntimeMs} ms" : "");
        SubmissionStatus = $"{VerdictTitle} · {score}";

        VerdictTests.Clear();
        foreach (var t in report.Tests)
        {
            VerdictTests.Add(new TestVerdictViewModel(
                t.IsSample ? $"Sample {t.Number}" : $"Hidden {t.Number}", t.IsSample, t.Verdict == Verdict.Accepted,
                VerdictName(t.Verdict), t.RuntimeMs, t.Input?.TrimEnd(), t.ExpectedOutput?.TrimEnd(), t.ActualOutput?.TrimEnd(), t.ErrorOutput?.TrimEnd()));
        }
        SelectedVerdictTest = VerdictTests.FirstOrDefault(t => !t.Passed && t.IsSample) ?? VerdictTests.FirstOrDefault(t => t.IsSample);
        SelectedBottomTab = 3;
    }

    private void UpdateBestLabel()
    {
        var attempts = _earlierAttempts + SubmissionHistory.Count;
        BestLabel = attempts == 0 ? "" : $"Best {_bestScore:0.##} / {Points:0.##} · {attempts} submission{(attempts == 1 ? "" : "s")}";
    }

    public string FindMistakesToolTip => IsGradedSession
        ? "AI hints are for practice only and are off during a session."
        : _mentor.IsAvailable
        ? "Runs your code, then HASA Mentor (AI) points at the lines that go wrong and explains why. It gives hints, not answers."
        : "Runs your code and marks compiler and runtime errors on their lines. (No AI is set up on this computer.)";

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (!_documents.TryGetValue(value.Info.Id, out var doc))
        {
            var language = value.Info.Id;
            var draft = _drafts.Load(Problem.Id, language);
            if (Problem.TemplateFor(language) is { } template)
            {
                // Fill-in drafts are the answers (JSON), not the whole program.
                var answers = SourceAssembler.ParseAnswers(draft);
                doc = NewBlankDocument(language, template, answers);
                SaveStatus = answers is not null && answers.Values.Any(a => a.Length > 0) ? "Restored your saved answers" : "";
            }
            else
            {
                doc = new TextDocument(draft ?? Problem.StarterCode[language]);
                doc.UndoStack.ClearAll();
                SaveStatus = draft is not null && draft != Problem.StarterCode[language] ? "Restored your saved code" : "";
            }
            doc.TextChanged += (_, _) => OnEdited(language);
            _documents[language] = doc;
        }
        Markers.Clear();
        Document = doc;
        Blanks = _blankRegions.GetValueOrDefault(value.Info.Id);
        CodeEdited?.Invoke();
        Highlighting = EditorHighlighting.For(value.Info, _theme.IsDark);
        if (value.IsAvailable) PreferredLanguage = value.Info.Id;
        RunCommand.NotifyCanExecuteChanged();
        FindMistakesCommand.NotifyCanExecuteChanged();
    }

    private bool CanRun() => !IsRunning && SelectedLanguage.IsAvailable && !IsCodeHidden;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task RunAsync() => RunCoreAsync();

    private async Task<LastRun?> RunCoreAsync()
    {
        IsRunning = true;
        SelectedBottomTab = 1;
        try
        {
            var tests = Problem.SampleTests.ToList();
            if (UseCustomInput) tests.Add(new TestCaseSpec(-1, Normalize(CustomInput), ExpectedOutput: null));

            var language = SelectedLanguage.Info.Id;
            var code = Document.Text;
            var source = SourceAssembler.Assemble(language, code, Problem.HarnessFor(language)).Code;
            var result = await _engine.JudgeAsync(new JudgeRequest(language, source, tests, Problem.BaseTimeLimitMs, Problem.MemoryLimitMb));

            _lastRun = new LastRun(language, code, result, tests);
            RunFinished?.Invoke(Mirror(language, result, tests) with { ProblemId = Problem.Id });
            ShowResult(result, tests);
            if (Problem.Id > 0)
            {
                var samplesPassed = result.Verdict != Verdict.CompileError && result.Results
                    .Zip(tests).Where(p => p.Second.ExpectedOutput is not null).All(p => p.First.Verdict == Verdict.Accepted);
                // In a session only an Accepted submission makes a problem solved; a Run counts as an attempt.
                _progress.RecordRun(Problem.Id, samplesPassed && !IsGradedSession);
            }
            return _lastRun;
        }
        catch (Exception e)
        {
            ShowFailure("Run failed", e.Message);
            return null;
        }
        finally
        {
            IsRunning = false;
        }
    }

    private static RunMirror Mirror(LanguageId language, JudgeResult result, IReadOnlyList<TestCaseSpec> tests)
    {
        var samples = result.Results.Zip(tests).Where(p => p.Second.ExpectedOutput is not null).ToList();
        var passed = samples.Count(p => p.First.Verdict == Verdict.Accepted);
        var total = tests.Count(t => t.ExpectedOutput is not null);
        string? output;
        string summary;
        if (result.Verdict == Verdict.CompileError)
        {
            summary = "Compile Error";
            output = result.CompileOutput;
        }
        else
        {
            var shown = samples.FirstOrDefault(p => p.First.Verdict != Verdict.Accepted).First ?? result.Results.FirstOrDefault();
            summary = total == 0 ? "Ran" : passed == total ? $"Samples passed {passed}/{total}" : $"{passed}/{total} samples passed";
            output = shown is null ? null : shown.Stderr.Length > 0 && shown.Verdict != Verdict.Accepted ? shown.ActualOutput + shown.Stderr : shown.ActualOutput;
        }
        if (output is { Length: > SubmissionLimits.MaxMirroredOutput }) output = output[..SubmissionLimits.MaxMirroredOutput];
        return new RunMirror(0, language, summary, passed, total, output);
    }

    private bool CanFindMistakes() => !IsGradedSession && !IsRunning && !IsMentorBusy && SelectedLanguage.IsAvailable;

    /// <summary>
    /// Runs the code if it changed since the last run, marks compiler/runtime errors, then asks HASA Mentor
    /// where the code goes wrong and marks those lines too.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanFindMistakes))]
    private async Task FindMistakesAsync()
    {
        _mentorCts?.Cancel();
        var cts = _mentorCts = new CancellationTokenSource();
        IsMentorBusy = true;
        try
        {
            var run = _lastRun is { } last && last.Language == SelectedLanguage.Info.Id && last.Code == Document.Text
                ? last
                : await RunCoreAsync();
            if (run is null) return;

            SelectedBottomTab = 2;
            MentorIssues.Clear();
            MentorSummary = null;
            MentorError = null;
            MentorProvider = null;
            HasMentorResult = false;
            ClearMarkers(MarkerSource.Mentor);
            MentorStatus = "HASA Mentor is reading your code…";

            var review = await _mentor.ReviewAsync(BuildMentorRequest(run), cts.Token);
            if (cts.IsCancellationRequested) return;

            // The code may have changed while the AI was thinking; markers are only placed on the code it read.
            var stale = Document.Text != run.Code;
            foreach (var issue in review.Issues)
            {
                var severity = issue.Severity switch
                {
                    IssueSeverity.Error => MarkerSeverity.Error,
                    IssueSeverity.Warning => MarkerSeverity.Warning,
                    _ => MarkerSeverity.Hint,
                };
                MentorIssues.Add(new MentorIssueViewModel(issue.Line, issue.EndLine, severity, issue.Title, issue.Explanation, issue.Hint));
                if (!stale && issue.Line <= Document.LineCount)
                    Markers.Add(new CodeMarker(Document, issue.Line, issue.EndLine, severity, MarkerSource.Mentor, issue.Title, issue.Explanation));
            }
            MentorSummary = review.Summary;
            MentorProvider = review.Provider;
            HasMentorResult = true;
            MentorStatus = review.Issues.Count == 0 ? "No problems found." : $"{review.Issues.Count} finding(s)";
            if (stale) MentorStatus += " · your code changed since, so lines may have moved";
        }
        catch (MentorUnavailableException e)
        {
            MentorError = e.Message;
            MentorStatus = Markers.Count > 0 ? "Compiler and runtime errors are marked in the editor." : "";
            HasMentorResult = true;
        }
        catch (OperationCanceledException)
        {
            // A newer request replaced this one.
        }
        finally
        {
            if (_mentorCts == cts) IsMentorBusy = false;
        }
    }

    private MentorRequest BuildMentorRequest(LastRun run)
    {
        var compileOutput = run.Result.Verdict is Verdict.CompileError ? run.Result.CompileOutput : null;
        var outcomes = compileOutput is not null
            ? []
            : run.Tests.Zip(run.Result.Results)
                .Where(p => p.First.ExpectedOutput is not null)
                .Select(p => new MentorTestOutcome(
                    $"Sample {p.First.Id}", VerdictName(p.Second.Verdict), p.First.Input, p.First.ExpectedOutput,
                    p.Second.ActualOutput, p.Second.Stderr))
                .ToList();
        return new MentorRequest(
            Problem.Title, Problem.StatementMarkdown, DifficultyName, SelectedLanguage.Info.Name,
            run.Code, Problem.UsesHarness, compileOutput, outcomes);
    }

    /// <summary>
    /// Autosave (FR-S-11): writes every changed language's code. Called every 5 s, when switching problems and when
    /// the window closes. Code that is back to the starter code is not kept.
    /// </summary>
    public void SaveDrafts()
    {
        if (_unsaved.Count == 0) return;
        var ok = true;
        foreach (var language in _unsaved.ToList())
        {
            var saved = true;
            if (_blankRegions.TryGetValue(language, out var blanks))
            {
                if (blanks.AllEmpty) _drafts.Delete(Problem.Id, language);
                else saved = _drafts.Save(Problem.Id, language, SourceAssembler.SerializeAnswers(blanks.Answers()));
                if (saved) _unsaved.Remove(language);
                ok &= saved;
                continue;
            }
            var code = _documents[language].Text;
            if (code == Problem.StarterCode[language]) _drafts.Delete(Problem.Id, language);
            else saved = _drafts.Save(Problem.Id, language, code);
            if (saved) _unsaved.Remove(language);
            ok &= saved;
        }
        SaveStatus = ok ? $"Saved {DateTime.Now:h:mm tt}" : "Couldn't save your code on this PC";
    }

    [RelayCommand]
    private void Reset()
    {
        Markers.Clear();
        var language = SelectedLanguage.Info.Id;
        if (Problem.TemplateFor(language) is { } template)
        {
            // Replacing the text would lose the blanks: start a fresh fill-in document instead.
            var doc = NewBlankDocument(language, template, null);
            doc.TextChanged += (_, _) => OnEdited(language);
            _documents[language] = doc;
            _unsaved.Add(language);
            Document = doc;
            Blanks = _blankRegions[language];
            return;
        }
        Document.Text = Problem.StarterCode[language];
    }

    private TextDocument NewBlankDocument(LanguageId language, string template, IReadOnlyDictionary<int, string>? answers)
    {
        var regions = BlankRegions.Create(template, answers, Problem.BlankHintsFor(language));
        _blankRegions[language] = regions;
        return regions.Document;
    }

    [RelayCommand]
    private void GoToLine(int line) => GoToLineRequested?.Invoke(line);

    private void ShowResult(JudgeResult result, IReadOnlyList<TestCaseSpec> tests)
    {
        CaseResults.Clear();
        CompileMessages.Clear();
        ClearMarkers(MarkerSource.Compiler);
        ClearMarkers(MarkerSource.Runtime);
        HasResult = true;
        ResultTitle = VerdictName(result.Verdict);
        ResultPassed = result.Verdict == Verdict.Accepted;

        if (result.Verdict is Verdict.CompileError or Verdict.SystemError)
        {
            HasCompileError = true;
            var studentLines = Document.LineCount;
            foreach (var m in CompilerMessageParser.Parse(result.CompileOutput))
            {
                // Lines past the student's code belong to the hidden test program.
                var line = m.Line is { } l && l <= studentLines ? l : (int?)null;
                CompileMessages.Add(m with { Line = line });
            }
            if (result.Verdict == Verdict.CompileError) MarkCompileErrors();
            ResultSummary = result.Verdict == Verdict.CompileError ? "Click a line number to jump to it." : "";
            SelectedCaseResult = null;
            return;
        }

        HasCompileError = false;
        foreach (var (test, r) in tests.Zip(result.Results))
        {
            var isCustom = test.ExpectedOutput is null;
            CaseResults.Add(new CaseResultViewModel(
                isCustom ? "Custom" : $"Case {test.Id}",
                isCustom ? (r.Verdict == Verdict.Accepted ? null : false) : r.Verdict == Verdict.Accepted,
                VerdictName(r.Verdict),
                test.Input.TrimEnd(),
                r.ActualOutput.TrimEnd(),
                test.ExpectedOutput,
                r.Stderr,
                r.RuntimeMs));
        }
        MarkRuntimeError(result);

        ResultSummary = $"{result.PassedCount} / {result.TotalCount} sample cases passed · Runtime {result.MaxRuntimeMs} ms";
        SelectedCaseResult = CaseResults.FirstOrDefault(c => c.Passed == false) ?? CaseResults.FirstOrDefault();
    }

    /// <summary>One marker per line the compiler complains about (exact, no AI).</summary>
    private void MarkCompileErrors()
    {
        foreach (var group in CompileMessages.Where(m => m.Line is not null).GroupBy(m => m.Line!.Value).Take(20))
        {
            var text = string.Join("\n", group.Select(m => m.Text.Trim()).Distinct().Take(3));
            Markers.Add(new CodeMarker(Document, group.Key, group.Key, MarkerSeverity.Error, MarkerSource.Compiler, "Compile error", text));
        }
    }

    /// <summary>Marks the line in the student's code where the first crash happened, from the error output.</summary>
    private void MarkRuntimeError(JudgeResult result)
    {
        var crash = result.Results.FirstOrDefault(r => r.Verdict == Verdict.RuntimeError && !string.IsNullOrWhiteSpace(r.Stderr));
        if (crash is null) return;
        var lines = CompilerMessageParser.Parse(crash.Stderr).Where(m => m.Line is { } l && l <= Document.LineCount).ToList();
        if (lines.Count == 0) return;
        // Python prints the innermost frame last; the other runtimes print it first.
        var frame = SelectedLanguage.Info.Id == LanguageId.Python ? lines[^1] : lines[0];
        var message = crash.Stderr.Replace("\r\n", "\n").Split('\n').Select(s => s.Trim()).LastOrDefault(s => s.Length > 0) ?? "";
        if (SelectedLanguage.Info.Id != LanguageId.Python)
            message = crash.Stderr.Replace("\r\n", "\n").Split('\n').Select(s => s.Trim()).FirstOrDefault(s => s.Length > 0) ?? message;
        Markers.Add(new CodeMarker(Document, frame.Line!.Value, frame.Line.Value, MarkerSeverity.Error, MarkerSource.Runtime, "The program crashed here", message));
    }

    private void ClearMarkers(MarkerSource source)
    {
        foreach (var m in Markers.Where(m => m.Source == source || m.IsDeleted).ToList()) Markers.Remove(m);
    }

    private void ShowFailure(string title, string message)
    {
        CaseResults.Clear();
        CompileMessages.Clear();
        HasResult = true;
        HasCompileError = true;
        ResultTitle = title;
        ResultPassed = false;
        ResultSummary = "";
        CompileMessages.Add(new CompilerMessage(message, null));
    }

    private static string Normalize(string input)
    {
        var text = input.Replace("\r\n", "\n");
        return text.EndsWith('\n') ? text : text + "\n";
    }

    public static string VerdictName(Verdict v) => v switch
    {
        Verdict.Accepted => "Accepted",
        Verdict.WrongAnswer => "Wrong Answer",
        Verdict.CompileError => "Compile Error",
        Verdict.RuntimeError => "Runtime Error",
        Verdict.TimeLimitExceeded => "Time Limit Exceeded",
        Verdict.MemoryLimitExceeded => "Memory Limit Exceeded",
        Verdict.OutputLimitExceeded => "Output Limit Exceeded",
        Verdict.BlankRuleFailed => "Blank Rule Failed",
        Verdict.Pending => "Judging…",
        _ => "System Error",
    };
}
