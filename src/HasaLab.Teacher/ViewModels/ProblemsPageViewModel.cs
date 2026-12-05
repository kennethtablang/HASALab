using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Content;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Hub.Teaching;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

public sealed record TestRow(string Label, bool IsSample, string Input, string Expected, string Details);

public sealed record ValidationRow(string Language, string Outcome, bool Passed, bool Failed, string? Detail);

/// <summary>
/// The problem bank in HASA Console: browse, create, edit, duplicate and delete problems (FR-T-03..05), validate and
/// publish them (FR-T-06), and share them as <c>.hasa</c> packages (FR-T-08).
/// </summary>
public sealed partial class ProblemsPageViewModel(ConsoleHost host, TeacherContext teacher, ThemeService theme) : PageViewModel
{
    private const string StatementTemplate =
        "Describe the task in one or two sentences.\n\n## Input\nWhat the program reads.\n\n## Output\nWhat the program prints.\n\n" +
        "## Example\nInput:\n```\n1 2\n```\nOutput:\n```\n3\n```\n";

    private List<ProblemSummary> _all = [];
    private List<TopicOption>? _topics;
    private List<DifficultyOption>? _difficulties;

    /// <summary>A problem was added, changed, published or removed (the activity builder's list follows).</summary>
    public event Action? Changed;

    /// <summary>Asks the window for a <c>.hasa</c> file to open (null = cancelled).</summary>
    public Func<string?>? PickPackageToOpen { get; set; }

    /// <summary>Asks the window where to save a <c>.hasa</c> file, given a suggested name (null = cancelled).</summary>
    public Func<string, string?>? PickPackageToSave { get; set; }

    public ObservableCollection<ProblemSummary> Problems { get; } = [];
    public ObservableCollection<TestRow> Tests { get; } = [];
    public ObservableCollection<ValidationRow> Validation { get; } = [];

    public IReadOnlyList<string> Modules { get; } = ["All modules", "Module 1: Procedural", "Module 2: Object-Oriented", "Module 3: Event-Driven"];
    public IReadOnlyList<string> Levels { get; } =
        ["All levels", .. Enum.GetValues<DifficultyLevel>().Select(d => System.Text.RegularExpressions.Regex.Replace(d.ToString(), "(?<=[a-z])(?=[A-Z])", " "))];
    public IReadOnlyList<string> Shows { get; } = ["All problems", "My problems", "Drafts"];

    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial int ModuleIndex { get; set; }
    [ObservableProperty] public partial int LevelIndex { get; set; }
    [ObservableProperty] public partial int ShowIndex { get; set; }
    [ObservableProperty] public partial string CountText { get; set; } = "";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial ProblemSummary? SelectedProblem { get; set; }

    public bool HasProblem => SelectedProblem is not null;

    /// <summary>The selected problem as the editor sees it (access, published, locked).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit), nameof(CanDelete), nameof(CanPublish), nameof(CanUnpublish), nameof(StatusText), nameof(AccessNote))]
    public partial ProblemDraft? Current { get; set; }

    public bool CanEdit => Current?.Access == ProblemAccess.Editable;
    public bool CanDelete => Current?.Access == ProblemAccess.Editable;
    public bool CanPublish => Current is { IsPublished: false } c && c.Access != ProblemAccess.NotYours;
    public bool CanUnpublish => Current is { IsPublished: true, Access: ProblemAccess.Editable };

    public string StatusText => Current is null ? "" : Current.IsPublished ? "Published" : "Draft";

    public string? AccessNote => Current?.Access switch
    {
        ProblemAccess.Bundled => "From the HASA problem bank: read-only. Duplicate it to make your own version.",
        ProblemAccess.NotYours => "Another teacher's problem: read-only. Duplicate it to make your own version.",
        _ when Current?.JudgingLocked == true => "Students have submitted to this problem: its tests, limits and harness are fixed. Duplicate it to change them.",
        _ when Current?.IsPublished == false => "Draft: students can't get it yet. Publish it to validate the reference solutions and add it to activities.",
        _ => null,
    };

    [ObservableProperty] public partial string Statement { get; set; } = "";
    [ObservableProperty] public partial string Limits { get; set; } = "";
    [ObservableProperty] public partial string LanguagesText { get; set; } = "";
    [ObservableProperty] public partial string? ValidationSummary { get; set; }
    [ObservableProperty] public partial bool ValidationPassed { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(ValidateCommand), nameof(PublishCommand))]
    public partial bool IsValidating { get; set; }

    /// <summary>The open form, while creating or editing a problem.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsEditing), nameof(IsBrowsing))]
    public partial ProblemEditorViewModel? Editor { get; set; }

    public bool IsEditing => Editor is not null;
    public bool IsBrowsing => Editor is null;

    [ObservableProperty] public partial bool IsConfirmingDelete { get; set; }

    partial void OnSearchChanged(string value) => Filter();
    partial void OnModuleIndexChanged(int value) => Filter();
    partial void OnLevelIndexChanged(int value) => Filter();
    partial void OnShowIndexChanged(int value) => Filter();

    partial void OnSelectedProblemChanged(ProblemSummary? value)
    {
        Validation.Clear();
        ValidationSummary = null;
        IsConfirmingDelete = false;
        Current = null;
        if (value is not null) _ = OpenAsync(value.ProblemId);
    }

    public async Task LoadAsync(int? select = null)
    {
        await RunAsync(async () =>
        {
            _all = await host.RunAsync<ProblemCatalog, List<ProblemSummary>>(c => c.ListAsync());
            Filter();
        });
        if (select is { } id)
        {
            if (Problems.All(p => p.ProblemId != id))
            {
                // Make sure the problem just saved or imported is visible.
                Search = "";
                ModuleIndex = LevelIndex = ShowIndex = 0;
            }
            SelectedProblem = null;   // reopen even if it was already selected
            SelectedProblem = Problems.FirstOrDefault(p => p.ProblemId == id);
        }
        SelectedProblem ??= Problems.FirstOrDefault();
    }

    private void Filter()
    {
        var words = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var keep = SelectedProblem?.ProblemId;
        Problems.Clear();
        foreach (var p in _all.Where(p => ModuleIndex == 0 || p.Module == ModuleIndex)
                     .Where(p => LevelIndex == 0 || (int)p.Difficulty == LevelIndex)
                     .Where(p => ShowIndex switch { 1 => p.AuthorId == teacher.TeacherId, 2 => !p.IsPublished, _ => true })
                     .Where(p => words.All(w => $"{p.Code} {p.Title} {p.TopicCode} {p.TopicTitle}".Contains(w, StringComparison.OrdinalIgnoreCase))))
            Problems.Add(p);
        CountText = $"{Problems.Count} of {_all.Count}";
        if (keep is { } id && Problems.FirstOrDefault(p => p.ProblemId == id) is { } same) SelectedProblem = same;
    }

    private async Task OpenAsync(int problemId)
    {
        ProblemDetail? detail = null;
        ProblemDraft? draft = null;
        if (!await RunAsync(async () =>
            {
                detail = await host.RunAsync<ProblemCatalog, ProblemDetail>(c => c.GetAsync(problemId));
                draft = await host.RunAsync<ProblemEditor, ProblemDraft>(e => e.GetAsync(teacher.TeacherId, problemId));
            }, busy: false)) return;
        if (SelectedProblem?.ProblemId != problemId) return;
        Current = draft;
        Statement = detail!.StatementMarkdown;
        Limits = $"Time limit {detail.TimeLimitMs} ms (scaled per language) · Memory {detail.MemoryLimitMb} MB · {detail.Summary.DefaultPoints:0.##} default points";
        LanguagesText = string.Join(" · ", detail.Summary.Languages.Select(l =>
            LanguageInfo.Get(l).Name + (detail.LanguagesWithReference.Contains(l) ? "" : " (no reference)")));
        Tests.Clear();
        var number = 0;
        foreach (var t in detail.Tests)
        {
            number++;
            Tests.Add(new TestRow($"{(t.IsSample ? "Sample" : "Hidden")} {number}", t.IsSample,
                Trim(t.Input), t.ExpectedOutput is null ? "(no expected output: run only)" : Trim(t.ExpectedOutput),
                $"weight {t.Weight} · {t.CompareMode}"));
        }
    }

    // ── Validate and publish (FR-T-06) ──────────────────────────────────────────────────

    private bool CanValidate() => !IsValidating;

    [RelayCommand(CanExecute = nameof(CanValidate))]
    private async Task ValidateAsync()
    {
        if (SelectedProblem is not { } problem) return;
        await ValidateOrPublishAsync(problem.ProblemId, async () =>
            new PublishResult(false, await host.RunAsync<ProblemCatalog, ProblemValidation>(c => c.ValidateAsync(problem.ProblemId))));
    }

    [RelayCommand(CanExecute = nameof(CanValidate))]
    private async Task PublishAsync()
    {
        if (SelectedProblem is not { } problem) return;
        var published = await ValidateOrPublishAsync(problem.ProblemId,
            () => host.RunAsync<ProblemEditor, PublishResult>(e => e.PublishAsync(teacher.TeacherId, problem.ProblemId)));
        if (!published) return;
        var rows = Validation.ToList();
        var summary = ValidationSummary;
        await LoadAsync(problem.ProblemId);
        foreach (var row in rows) Validation.Add(row);   // keep showing what was checked
        ValidationSummary = summary;
        ValidationPassed = true;
        Notice = "Published: it can now be added to activities.";
        Changed?.Invoke();
    }

    /// <returns>True when the problem was published.</returns>
    private async Task<bool> ValidateOrPublishAsync(int problemId, Func<Task<PublishResult>> run)
    {
        IsValidating = true;
        Validation.Clear();
        ValidationSummary = "Judging every reference solution on every test…";
        try
        {
            PublishResult? result = null;
            if (!await RunAsync(async () => result = await run(), busy: false))
            {
                ValidationSummary = null;
                return false;
            }
            if (SelectedProblem?.ProblemId != problemId) return false;
            ShowValidation(result!.Validation);
            return result.Published;
        }
        finally
        {
            IsValidating = false;
        }
    }

    private void ShowValidation(ProblemValidation result)
    {
        foreach (var l in result.Languages)
        {
            Validation.Add(new ValidationRow(LanguageInfo.Get(l.Language).Name, l.Outcome switch
            {
                ValidationOutcome.Passed => $"Passed {l.Passed}/{l.Total} · slowest {l.MaxRuntimeMs} ms",
                ValidationOutcome.Failed => $"Failed · {l.Passed}/{l.Total} passed",
                ValidationOutcome.NoReference => "No reference solution",
                _ => "Compiler not installed",
            }, l.Outcome == ValidationOutcome.Passed, l.Outcome == ValidationOutcome.Failed,
                l.Outcome == ValidationOutcome.NoReference ? null : l.Detail));   // the outcome already says it
        }
        ValidationPassed = result.IsValid;
        ValidationSummary = result.IsValid
            ? "Valid: every reference solution passes every test."
            : result.Languages.Any(l => l.Outcome == ValidationOutcome.Failed)
                ? "Not valid: a reference solution fails. Check the tests or the reference."
                : "Couldn't validate: add a reference solution in a language whose compiler is installed on this PC.";
    }

    [RelayCommand]
    private async Task UnpublishAsync()
    {
        if (SelectedProblem is not { } problem) return;
        if (!await RunAsync(() => host.RunAsync<ProblemEditor>(e => e.UnpublishAsync(teacher.TeacherId, problem.ProblemId)))) return;
        await LoadAsync(problem.ProblemId);
        Notice = "Unpublished: it's a draft again. Activities that already have it keep it.";
        Changed?.Invoke();
    }

    // ── Create, edit, duplicate, delete (FR-T-03..05) ──────────────────────────────────

    [RelayCommand]
    private async Task NewAsync()
    {
        if (!await EnsureOptionsAsync()) return;
        var topic = _topics!.FirstOrDefault(t => t.Code == "P3") ?? _topics!.First();
        var level = DifficultyLevel.Easy;
        var draft = new ProblemDraft(null, "", topic.TopicId, level, 3, ProblemType.WriteProgram,
            _difficulties!.FirstOrDefault(d => d.Level == level)?.DefaultTimeLimitMs ?? 1000, 256, CompareMode.IgnoreTrailingWhitespace,
            StatementTemplate, [new LanguageDraft(LanguageId.Python, "", null, "")], [new TestDraft("1 2\n", "3\n", true, 1)]);
        Open(draft);
    }

    [RelayCommand]
    private async Task EditAsync()
    {
        if (Current is not { Access: ProblemAccess.Editable } draft || !await EnsureOptionsAsync()) return;
        Open(draft);
    }

    private void Open(ProblemDraft draft)
    {
        Notice = null;
        Error = null;
        IsConfirmingDelete = false;
        Editor?.Detach();
        Editor = new ProblemEditorViewModel(draft, _topics!, _difficulties!, theme);
    }

    [RelayCommand]
    private void CancelEdit()
    {
        Editor?.Detach();
        Editor = null;
        Error = null;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Editor is not { } editor) return;
        var (draft, problem) = editor.ToDraft();
        if (problem is not null)
        {
            Error = problem;
            return;
        }
        var id = 0;
        if (!await RunAsync(async () => id = await host.RunAsync<ProblemEditor, int>(e => e.SaveAsync(teacher.TeacherId, draft!)))) return;
        var wasPublished = Current is { IsPublished: true } && !editor.IsNew;
        editor.Detach();
        Editor = null;
        await LoadAsync(id);
        // Current reloads in the background; the list already knows the new status.
        Notice = _all.FirstOrDefault(p => p.ProblemId == id)?.IsPublished == true
            ? "Saved."
            : wasPublished
                ? "Saved. The tests or solutions changed, so it's a draft again: publish it to validate it."
                : "Saved as a draft. Publish it to validate the reference solutions and use it in activities.";
        Changed?.Invoke();
    }

    [RelayCommand]
    private async Task DuplicateAsync()
    {
        if (SelectedProblem is not { } problem) return;
        var copy = 0;
        if (!await RunAsync(async () => copy = await host.RunAsync<ProblemEditor, int>(e => e.DuplicateAsync(teacher.TeacherId, problem.ProblemId)))) return;
        await LoadAsync(copy);
        Notice = "Duplicated. The copy is yours to edit; it's a draft until you publish it.";
        Changed?.Invoke();
    }

    [RelayCommand]
    private void AskDelete()
    {
        Notice = null;
        Error = null;
        IsConfirmingDelete = true;
    }

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    [RelayCommand]
    private async Task ConfirmDeleteAsync()
    {
        IsConfirmingDelete = false;
        if (SelectedProblem is not { } problem) return;
        if (!await RunAsync(() => host.RunAsync<ProblemEditor>(e => e.DeleteAsync(teacher.TeacherId, problem.ProblemId)))) return;
        SelectedProblem = null;
        await LoadAsync();
        Notice = $"Deleted \"{problem.Title}\".";
        Changed?.Invoke();
    }

    /// <summary>The difficulty levels changed on the Lab page (FR-T-03a): read them again when next needed.</summary>
    public void ForgetOptions() => _difficulties = null;

    private async Task<bool> EnsureOptionsAsync()
    {
        if (_topics is not null && _difficulties is not null) return true;
        return await RunAsync(async () =>
        {
            _topics = await host.RunAsync<ProblemEditor, List<TopicOption>>(e => e.TopicsAsync());
            _difficulties = await host.RunAsync<ProblemEditor, List<DifficultyOption>>(e => e.DifficultiesAsync());
        }, busy: false);
    }

    // ── .hasa packages (FR-T-08) ─────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (SelectedProblem is not { } problem) return;
        var name = $"{problem.Code.TrimStart('#')} {problem.Title}";
        foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '-');
        if (PickPackageToSave?.Invoke(name + HasaArchive.Extension) is not { } path) return;
        if (await RunAsync(async () =>
            {
                var package = await host.RunAsync<ProblemEditor, ProblemPackage>(e => e.ExportAsync(teacher.TeacherId, problem.ProblemId));
                await using var file = File.Create(path);
                HasaArchive.Write(package, file);
            }))
            Notice = $"Exported to {Path.GetFileName(path)}. It includes the hidden tests and reference solutions: share it with teachers only.";
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (PickPackageToOpen?.Invoke() is not { } path) return;
        var id = 0;
        if (!await RunAsync(async () =>
            {
                ProblemPackage package;
                await using (var file = File.OpenRead(path)) package = HasaArchive.Read(file);
                id = await host.RunAsync<ProblemEditor, int>(e => e.ImportAsync(teacher.TeacherId, package));
            })) return;
        await LoadAsync(id);
        Notice = $"Imported \"{SelectedProblem?.Title}\" as a draft. Check it, then publish it to validate the reference solutions.";
        Changed?.Invoke();
    }

    private static string Trim(string text) => text.Length > 600 ? text[..600].TrimEnd() + "\n…" : text.TrimEnd();
}
