using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Models;
using HasaLab.Judge;
using HasaLab.Judge.Diagnostics;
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

public sealed record SampleCaseViewModel(int Number, string Input, string Expected, string? Explanation)
{
    public string Label => $"Case {Number}";
    public string Title => $"Example {Number}";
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

/// <summary>
/// The LeetCode-style workspace (§4.1): language picker, editor, ▶ Run against sample cases with the
/// built-in compiler, and a test-result panel. Runs are local and never count as submissions.
/// </summary>
public sealed partial class WorkspaceViewModel : ObservableObject
{
    private readonly JudgeEngine _engine;
    private readonly ThemeService _theme;
    private readonly Dictionary<LanguageId, TextDocument> _documents = [];

    public WorkspaceViewModel(JudgeEngine engine, ThemeService theme, ProblemModel problem)
    {
        _engine = engine;
        _theme = theme;
        Problem = problem;
        _theme.ThemeChanged += _ =>
        {
            Highlighting = EditorHighlighting.For(SelectedLanguage.Info, _theme.IsDark);
            OnPropertyChanged(nameof(ThemeIcon));
            OnPropertyChanged(nameof(ThemeToolTip));
        };

        var available = engine.Runners.AvailableLanguages.ToHashSet();
        Languages = LanguageInfo.All
            .Where(l => problem.StarterCode.ContainsKey(l.Id))
            .Select(l => new LanguageOption(l, available.Contains(l.Id)))
            .ToList();

        Samples = problem.Samples
            .Select((s, i) => new SampleCaseViewModel(i + 1, s.Input.TrimEnd(), s.ExpectedOutput, s.Explanation))
            .ToList();
        SelectedSample = Samples.FirstOrDefault();
        CustomInput = problem.Samples.FirstOrDefault()?.Input.TrimEnd() ?? "";

        SelectedLanguage = Languages.FirstOrDefault(l => l.Info.Id == LanguageId.Java && l.IsAvailable)
                           ?? Languages.FirstOrDefault(l => l.IsAvailable)
                           ?? Languages[0];
    }

    public ProblemModel Problem { get; }
    public string DifficultyName => Difficulties.Name(Problem.Difficulty);
    public string DifficultyColor => Difficulties.ColorHex(Problem.Difficulty);
    public string TopicLabel => $"{Problem.TopicCode} · {Problem.TopicTitle}";

    public IReadOnlyList<LanguageOption> Languages { get; }
    public IReadOnlyList<SampleCaseViewModel> Samples { get; }

    /// <summary>Raised when a compile error's line number is clicked; the view moves the caret.</summary>
    public event Action<int>? GoToLineRequested;

    [ObservableProperty] public partial LanguageOption SelectedLanguage { get; set; }
    [ObservableProperty] public partial TextDocument Document { get; set; } = new();
    [ObservableProperty] public partial IHighlightingDefinition? Highlighting { get; set; }

    [ObservableProperty] public partial SampleCaseViewModel? SelectedSample { get; set; }
    [ObservableProperty] public partial bool UseCustomInput { get; set; }
    [ObservableProperty] public partial string CustomInput { get; set; }

    /// <summary>0 = Testcase tab, 1 = Test Result tab.</summary>
    [ObservableProperty] public partial int SelectedBottomTab { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(RunCommand))]
    public partial bool IsRunning { get; set; }

    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial string ResultTitle { get; set; } = "";
    [ObservableProperty] public partial bool ResultPassed { get; set; }
    [ObservableProperty] public partial string ResultSummary { get; set; } = "";
    [ObservableProperty] public partial bool HasCompileError { get; set; }
    [ObservableProperty] public partial CaseResultViewModel? SelectedCaseResult { get; set; }

    /// <summary>Shown in a banner, e.g. when a toolchain fails its integrity check.</summary>
    [ObservableProperty] public partial string? Warning { get; set; }

    public ObservableCollection<CaseResultViewModel> CaseResults { get; } = [];
    public ObservableCollection<CompilerMessage> CompileMessages { get; } = [];

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (!_documents.TryGetValue(value.Info.Id, out var doc))
        {
            doc = new TextDocument(Problem.StarterCode[value.Info.Id]);
            _documents[value.Info.Id] = doc;
        }
        Document = doc;
        Highlighting = EditorHighlighting.For(value.Info, _theme.IsDark);
        RunCommand.NotifyCanExecuteChanged();
    }

    private bool CanRun() => !IsRunning && SelectedLanguage.IsAvailable;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        IsRunning = true;
        SelectedBottomTab = 1;
        try
        {
            var tests = Problem.SampleTests.ToList();
            if (UseCustomInput) tests.Add(new TestCaseSpec(-1, Normalize(CustomInput), ExpectedOutput: null));

            var result = await _engine.JudgeAsync(new JudgeRequest(
                SelectedLanguage.Info.Id, Document.Text, tests, Problem.BaseTimeLimitMs, Problem.MemoryLimitMb));

            ShowResult(result, tests);
        }
        catch (Exception e)
        {
            ShowFailure("Run failed", e.Message);
        }
        finally
        {
            IsRunning = false;
        }
    }

    /// <summary>Segoe MDL2 glyph for the theme button: a sun in dark mode (go light), a moon in light mode.</summary>
    public string ThemeIcon => _theme.IsDark ? "" : "";
    public string ThemeToolTip => _theme.IsDark ? "Switch to light mode" : "Switch to dark mode";

    [RelayCommand]
    private void ToggleTheme() => _theme.Toggle();

    [RelayCommand]
    private void Reset()
    {
        Document.Text = Problem.StarterCode[SelectedLanguage.Info.Id];
    }

    [RelayCommand]
    private void GoToLine(int line) => GoToLineRequested?.Invoke(line);

    private void ShowResult(JudgeResult result, IReadOnlyList<TestCaseSpec> tests)
    {
        CaseResults.Clear();
        CompileMessages.Clear();
        HasResult = true;
        ResultTitle = VerdictName(result.Verdict);
        ResultPassed = result.Verdict == Verdict.Accepted;

        if (result.Verdict is Verdict.CompileError or Verdict.SystemError)
        {
            HasCompileError = true;
            foreach (var m in CompilerMessageParser.Parse(result.CompileOutput)) CompileMessages.Add(m);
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

        ResultSummary = $"{result.PassedCount} / {result.TotalCount} sample cases passed · Runtime {result.MaxRuntimeMs} ms";
        SelectedCaseResult = CaseResults.FirstOrDefault(c => c.Passed == false) ?? CaseResults.FirstOrDefault();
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
        _ => "System Error",
    };
}
