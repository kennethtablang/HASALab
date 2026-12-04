using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Content;
using HasaLab.Hub.Teaching;
using HasaLab.Judge.Assembly;
using HasaLab.Student.Editor;
using HasaLab.Teacher.Services;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

namespace HasaLab.Teacher.ViewModels;

public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>One blank of a fill-in template (§6.2) as edited: the reference answer, an optional rule and a hint.</summary>
public sealed partial class BlankEditorRow : ObservableObject
{
    public BlankEditorRow(int no, string answer, BlankSpec? spec)
    {
        No = no;
        Answer = answer;
        Match = BlankRules.FirstOrDefault(r => r.Value == (spec?.Match ?? BlankMatchMode.None)) ?? BlankRules[0];
        Pattern = spec?.Pattern ?? "";
        Hint = spec?.Hint ?? "";
    }

    public static IReadOnlyList<Choice<BlankMatchMode>> BlankRules { get; } =
    [
        new(BlankMatchMode.None, "Any answer that passes the tests"),
        new(BlankMatchMode.Exact, "Exactly"),
        new(BlankMatchMode.CaseInsensitive, "Exactly, ignoring case"),
        new(BlankMatchMode.Regex, "Matches the regular expression"),
    ];

    public int No { get; }
    public string Label => $"Blank {No}";

    /// <summary>The reference answer: the template with every answer filled in is the reference solution.</summary>
    [ObservableProperty] public partial string Answer { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasRule))] public partial Choice<BlankMatchMode> Match { get; set; }
    [ObservableProperty] public partial string Pattern { get; set; }
    [ObservableProperty] public partial string Hint { get; set; }

    public bool HasRule => Match.Value != BlankMatchMode.None;

    public BlankSpec ToSpec() => new(No, Match.Value, HasRule ? Pattern : null, string.IsNullOrWhiteSpace(Hint) ? null : Hint.Trim());
}

/// <summary>One language of the problem being edited (FR-T-04): starter, reference solution and optional harness.</summary>
public sealed partial class LanguageEditorRow : ObservableObject
{
    public LanguageEditorRow(LanguageInfo info, LanguageDraft? draft, bool dark, bool harnessLocked)
    {
        Info = info;
        HarnessLocked = harnessLocked;
        IsOn = draft is not null;
        Starter = new TextDocument(draft?.Starter ?? "");
        Solution = new TextDocument(draft?.Solution ?? "");
        Harness = new TextDocument(draft?.Harness ?? "");
        Template = new TextDocument(draft?.Template ?? "");
        Highlighting = EditorHighlighting.For(info, dark);

        // Fill-in: the reference answers are read back from the stored reference solution.
        var answers = draft?.Template is { } t && draft.Solution is { } s ? SourceAssembler.TryExtractAnswers(t, s) : null;
        SyncBlanks(answers, draft?.Blanks);
        Template.TextChanged += (_, _) => SyncBlanks(null, null);
    }

    public TextDocument Template { get; }

    /// <summary>One row per <c>{{blank:n}}</c> in <see cref="Template"/>, kept in step as the template is edited.</summary>
    public ObservableCollection<BlankEditorRow> BlankRows { get; } = [];

    private void SyncBlanks(IReadOnlyDictionary<int, string>? answers, IReadOnlyList<BlankSpec>? specs)
    {
        var numbers = SourceAssembler.FindBlanks(Template.Text);
        if (answers is null && specs is null && numbers.SequenceEqual(BlankRows.Select(r => r.No))) return;
        var old = BlankRows.ToDictionary(r => r.No);
        BlankRows.Clear();
        foreach (var no in numbers)
            BlankRows.Add(old.TryGetValue(no, out var kept) ? kept
                : new BlankEditorRow(no, answers?.GetValueOrDefault(no) ?? "", specs?.FirstOrDefault(b => b.No == no)));
    }

    public LanguageInfo Info { get; }
    public string Name => Info.Name;
    public TextDocument Starter { get; }
    public TextDocument Solution { get; }
    public TextDocument Harness { get; }

    /// <summary>Students have submitted: the harness is part of judging and can't change.</summary>
    public bool HarnessLocked { get; }

    [ObservableProperty] public partial bool IsOn { get; set; }
    [ObservableProperty] public partial IHighlightingDefinition? Highlighting { get; set; }

    public LanguageDraft ToDraft(bool fillIn)
    {
        if (!fillIn) return new(Info.Id, Starter.Text, Harness.Text, Solution.Text);
        var answers = BlankRows.ToDictionary(r => r.No, r => r.Answer);
        var solution = answers.Values.Any(a => a.Trim().Length > 0) ? SourceAssembler.FillBlanks(Template.Text, answers) : "";
        return new(Info.Id, "", Harness.Text, solution, Template.Text, [.. BlankRows.Select(r => r.ToSpec())]);
    }
}

/// <summary>One test case being edited (FR-T-05).</summary>
public sealed partial class TestEditorRow : ObservableObject
{
    public TestEditorRow(TestDraft draft)
    {
        Input = draft.Input;
        Expected = draft.ExpectedOutput ?? "";
        IsJudged = draft.ExpectedOutput is not null;
        IsSample = draft.IsSample;
        Weight = draft.Weight.ToString(CultureInfo.InvariantCulture);
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Label))] public partial int Number { get; set; }
    [ObservableProperty] public partial string Input { get; set; }
    [ObservableProperty] public partial string Expected { get; set; }

    /// <summary>False = run-only test (no expected output; e.g. a harness that prints its own checks).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Label))] public partial bool IsJudged { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Label))] public partial bool IsSample { get; set; }
    [ObservableProperty] public partial string Weight { get; set; }

    public string Label => $"Test {Number} · {(IsSample ? "sample" : "hidden")}{(IsJudged ? "" : " · run only")}";

    /// <summary>The draft, or a reason it can't be one.</summary>
    public (TestDraft? Draft, string? Problem) ToDraft() =>
        int.TryParse(Weight.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var w)
            ? (new TestDraft(Input, IsJudged ? Expected : null, IsSample, w), null)
            : (null, $"Test {Number}: the weight must be a whole number.");
}

/// <summary>
/// The problem form in HASA Console (FR-T-03..05): details, statement (with preview), languages with code editors,
/// and test cases. Rules are checked by <see cref="ProblemEditor"/> on save; this class only turns the form into a draft.
/// </summary>
public sealed partial class ProblemEditorViewModel : ObservableObject
{
    private readonly ThemeService _theme;

    public ProblemEditorViewModel(ProblemDraft draft, IReadOnlyList<TopicOption> topics, IReadOnlyList<DifficultyOption> difficulties, ThemeService theme)
    {
        _theme = theme;
        ProblemId = draft.ProblemId;
        JudgingLocked = draft.JudgingLocked;
        Topics = topics.Select(t => new Choice<int>(t.TopicId, $"{t.Code} · {t.Title}")).ToList();
        Difficulties = difficulties.Select(d => new Choice<DifficultyLevel>(d.Level, d.Name)).ToList();
        _defaultTimes = difficulties.ToDictionary(d => d.Level, d => d.DefaultTimeLimitMs);

        Title = draft.Title;
        Topic = Topics.FirstOrDefault(t => t.Value == draft.TopicId);
        Difficulty = Difficulties.FirstOrDefault(d => d.Value == draft.Difficulty) ?? Difficulties.FirstOrDefault();
        Bloom = BloomLevels.FirstOrDefault(b => b.Value == draft.BloomLevel) ?? BloomLevels[2];
        Type = Types.FirstOrDefault(t => t.Value == draft.Type) ?? Types[0];
        TimeLimit = draft.TimeLimitMs.ToString(CultureInfo.InvariantCulture);
        MemoryLimit = draft.MemoryLimitMb.ToString(CultureInfo.InvariantCulture);
        Compare = CompareModes.FirstOrDefault(c => c.Value == draft.CompareMode) ?? CompareModes[1];
        Statement = draft.StatementMarkdown;

        foreach (var info in LanguageInfo.All)
            Languages.Add(new LanguageEditorRow(info, draft.Languages.FirstOrDefault(l => l.Language == info.Id), theme.IsDark, draft.JudgingLocked));
        SelectedLanguage = Languages.FirstOrDefault(l => l.IsOn) ?? Languages.First(l => l.Info.Id == LanguageId.Python);
        foreach (var t in draft.Tests) Tests.Add(new TestEditorRow(t));
        Renumber();
        SelectedTest = Tests.FirstOrDefault();
        _theme.ThemeChanged += OnThemeChanged;
    }

    private readonly Dictionary<DifficultyLevel, int> _defaultTimes;

    public int? ProblemId { get; }
    public bool IsNew => ProblemId is null;

    /// <summary>Students have submitted: tests, comparison, limits and harnesses can't change (§15.7).</summary>
    public bool JudgingLocked { get; }
    public bool CanEditJudging => !JudgingLocked;

    public IReadOnlyList<Choice<int>> Topics { get; }
    public IReadOnlyList<Choice<DifficultyLevel>> Difficulties { get; }
    public IReadOnlyList<Choice<byte>> BloomLevels { get; } =
        [new(1, "1 · Remember"), new(2, "2 · Understand"), new(3, "3 · Apply"), new(4, "4 · Analyze"), new(5, "5 · Evaluate"), new(6, "6 · Create")];
    public IReadOnlyList<Choice<ProblemType>> Types { get; } =
        [new(ProblemType.WriteProgram, "Write a program"), new(ProblemType.FixBug, "Fix the bug (the starter code is the buggy program)"),
         new(ProblemType.FillBlanks, "Fill in the blanks (students type only in the blanks)")];
    public IReadOnlyList<Choice<CompareMode>> CompareModes { get; } =
    [
        new(CompareMode.Exact, "Exact match"),
        new(CompareMode.IgnoreTrailingWhitespace, "Ignore trailing spaces and blank lines (recommended)"),
        new(CompareMode.IgnoreAllWhitespace, "Ignore all whitespace"),
        new(CompareMode.CaseInsensitive, "Ignore upper/lower case"),
        new(CompareMode.FloatTolerance, "Numbers within 0.000001"),
    ];

    public ObservableCollection<LanguageEditorRow> Languages { get; } = [];
    public ObservableCollection<TestEditorRow> Tests { get; } = [];

    /// <summary>The form's open tab; a freshly opened form starts on Details.</summary>
    [ObservableProperty] public partial int Tab { get; set; }

    [ObservableProperty] public partial string Title { get; set; } = "";
    [ObservableProperty] public partial Choice<int>? Topic { get; set; }
    [ObservableProperty] public partial Choice<DifficultyLevel>? Difficulty { get; set; }
    [ObservableProperty] public partial Choice<byte> Bloom { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsFillIn), nameof(IsNotFillIn))] public partial Choice<ProblemType> Type { get; set; }

    /// <summary>Fill-in-the-blank problem: the code tabs show the template and blanks instead of starter and solution.</summary>
    public bool IsFillIn => Type?.Value == ProblemType.FillBlanks;
    public bool IsNotFillIn => !IsFillIn;

    /// <summary>The open code tab (Template, Blanks, Reference solution, Starter code, Harness).</summary>
    [ObservableProperty] public partial int CodeTab { get; set; }

    partial void OnTypeChanged(Choice<ProblemType> value) => CodeTab = value?.Value == ProblemType.FillBlanks ? 0 : 2;
    [ObservableProperty] public partial string TimeLimit { get; set; } = "";
    [ObservableProperty] public partial string MemoryLimit { get; set; } = "";
    [ObservableProperty] public partial Choice<CompareMode> Compare { get; set; }
    [ObservableProperty] public partial string Statement { get; set; } = "";
    [ObservableProperty] public partial LanguageEditorRow? SelectedLanguage { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasTest))] public partial TestEditorRow? SelectedTest { get; set; }

    public bool HasTest => SelectedTest is not null;

    /// <summary>Picking a difficulty on a new problem suggests that level's default time limit.</summary>
    partial void OnDifficultyChanged(Choice<DifficultyLevel>? value)
    {
        if (IsNew && value is not null && _defaultTimes.TryGetValue(value.Value, out var ms)) TimeLimit = ms.ToString(CultureInfo.InvariantCulture);
    }

    // ── Tests ────────────────────────────────────────────────────────────────────────

    [RelayCommand]
    private void AddTest()
    {
        var row = new TestEditorRow(new TestDraft("", "", Tests.Count == 0, 1));
        Tests.Add(row);
        Renumber();
        SelectedTest = row;
    }

    [RelayCommand]
    private void RemoveTest(TestEditorRow? row)
    {
        row ??= SelectedTest;
        if (row is null) return;
        var index = Tests.IndexOf(row);
        Tests.Remove(row);
        Renumber();
        SelectedTest = Tests.Count == 0 ? null : Tests[Math.Min(index, Tests.Count - 1)];
    }

    [RelayCommand]
    private void MoveTestUp(TestEditorRow? row) => Move(row ?? SelectedTest, -1);

    [RelayCommand]
    private void MoveTestDown(TestEditorRow? row) => Move(row ?? SelectedTest, +1);

    private void Move(TestEditorRow? row, int delta)
    {
        if (row is null) return;
        var from = Tests.IndexOf(row);
        var to = from + delta;
        if (from < 0 || to < 0 || to >= Tests.Count) return;
        Tests.Move(from, to);
        Renumber();
        SelectedTest = row;
    }

    private void Renumber()
    {
        for (var i = 0; i < Tests.Count; i++) Tests[i].Number = i + 1;
    }

    // ── Draft ────────────────────────────────────────────────────────────────────────

    /// <summary>The form as a draft, or the first thing that can't be read (a number field, a missing topic).</summary>
    public (ProblemDraft? Draft, string? Problem) ToDraft()
    {
        if (Topic is null) return (null, "Pick the topic this problem practises.");
        if (Difficulty is null) return (null, "Pick a difficulty level.");
        if (!int.TryParse(TimeLimit.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var time))
            return (null, "The time limit must be a whole number of milliseconds.");
        if (!int.TryParse(MemoryLimit.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var memory))
            return (null, "The memory limit must be a whole number of megabytes.");

        var tests = new List<TestDraft>();
        foreach (var row in Tests)
        {
            var (test, problem) = row.ToDraft();
            if (problem is not null) return (null, problem);
            tests.Add(test!);
        }

        return (new ProblemDraft(ProblemId, Title, Topic.Value, Difficulty.Value, Bloom.Value, Type.Value, time, memory, Compare.Value, Statement,
            [.. Languages.Where(l => l.IsOn).Select(l => l.ToDraft(IsFillIn))], tests), null);
    }

    private void OnThemeChanged(AppTheme _)
    {
        foreach (var l in Languages) l.Highlighting = EditorHighlighting.For(l.Info, _theme.IsDark);
    }

    /// <summary>Stops following theme changes once the form is closed.</summary>
    public void Detach() => _theme.ThemeChanged -= OnThemeChanged;
}
