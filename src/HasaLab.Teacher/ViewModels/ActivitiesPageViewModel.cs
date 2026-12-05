using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Hub.Teaching;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A language the problem offers; on = allowed in this activity (none on = all allowed).</summary>
public sealed partial class LanguageToggle(LanguageId id) : ObservableObject
{
    public LanguageId Id { get; } = id;
    public string Name { get; } = LanguageInfo.Get(id).Name;
    [ObservableProperty] public partial bool IsOn { get; set; }
}

/// <summary>A problem in the activity being built.</summary>
public sealed partial class ActivityProblemRow(ProblemSummary problem) : ObservableObject
{
    public ProblemSummary Problem { get; } = problem;
    public string Label => $"{Problem.Code} · {Problem.Title}";
    public string Details => $"{Problem.DifficultyName} · {Problem.TopicCode} {Problem.TopicTitle}";
    [ObservableProperty] public partial int Number { get; set; }
    [ObservableProperty] public partial string Points { get; set; } = problem.DefaultPoints.ToString("0.##", CultureInfo.InvariantCulture);
    public ObservableCollection<LanguageToggle> Languages { get; } = new(problem.Languages.Select(l => new LanguageToggle(l)));

    /// <summary>FR-T-28: the rubric HASA Mentor uses for this problem (null value = the module's default).</summary>
    [ObservableProperty] public partial Choice<int?>? Rubric { get; set; }
    public IReadOnlyList<Choice<int?>> RubricChoices { get; set; } = [];
}

/// <summary>The activity builder (FR-T-07): title, time limit, policies, problems with points and allowed languages.</summary>
public sealed partial class ActivitiesPageViewModel(ConsoleHost host, TeacherContext teacher) : PageViewModel
{
    /// <summary>Raised after a save, so Session's activity list refreshes.</summary>
    public event Action? Changed;

    private List<ProblemSummary> _bank = [];
    private ShieldTrigger _shield = ShieldTrigger.OnAccepted;

    public ObservableCollection<ActivitySummary> Activities { get; } = [];
    public ObservableCollection<ActivityProblemRow> Problems { get; } = [];
    public ObservableCollection<ProblemSummary> BankResults { get; } = [];

    [ObservableProperty] public partial ActivitySummary? SelectedActivity { get; set; }

    /// <summary>The activity in the editor; null = a new one.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EditorTitle), nameof(IsExisting))]
    public partial int? EditingId { get; set; }

    [ObservableProperty] public partial bool HasEditor { get; set; }
    [ObservableProperty] public partial string Title { get; set; } = "";
    [ObservableProperty] public partial string Duration { get; set; } = "60";
    [ObservableProperty] public partial bool AllowExternalPaste { get; set; }
    [ObservableProperty] public partial bool AllowAutoComplete { get; set; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEditProblems))]
    public partial bool ProblemsLocked { get; set; }

    public bool CanEditProblems => !ProblemsLocked;
    public bool IsExisting => EditingId is not null;
    public string EditorTitle => EditingId is null ? "New activity" : "Edit activity";

    [ObservableProperty] public partial string BankSearch { get; set; } = "";
    [ObservableProperty] public partial bool IsConfirmingDelete { get; set; }

    public string TotalText => $"{Problems.Count} problem{(Problems.Count == 1 ? "" : "s")} · {Problems.Sum(p => ParsePoints(p.Points) ?? 0):0.##} points";

    partial void OnBankSearchChanged(string value) => FilterBank();

    partial void OnSelectedActivityChanged(ActivitySummary? value)
    {
        if (value is not null && value.ActivityId != EditingId) _ = OpenAsync(value.ActivityId);
    }

    /// <summary>"Module default" plus the built-in and the teacher's own rubrics.</summary>
    public IReadOnlyList<Choice<int?>> RubricChoices { get; private set; } = [new(null, "Rubric: module default")];

    public async Task LoadRubricsAsync()
    {
        var list = await host.RunAsync<RubricService, IReadOnlyList<RubricSummary>>(r => r.ListAsync(teacher.TeacherId));
        RubricChoices = [new(null, "Rubric: module default"), .. list.Select(r => new Choice<int?>(r.RubricId, $"Rubric: {r.Name} ({r.MaxPoints} pts)"))];
        foreach (var row in Problems)
        {
            var current = row.Rubric?.Value;
            row.RubricChoices = RubricChoices;
            row.Rubric = RubricChoices.FirstOrDefault(c => c.Value == current) ?? RubricChoices[0];
        }
    }

    public async Task LoadAsync(int? select = null)
    {
        await RunAsync(async () =>
        {
            await LoadRubricsAsync();
            if (_bank.Count == 0) _bank = await host.RunAsync<ProblemCatalog, List<ProblemSummary>>(c => c.ListAsync());
            var list = await host.RunAsync<ActivityService, List<ActivitySummary>>(a => a.ListAsync(teacher.TeacherId));
            Activities.Clear();
            foreach (var a in list) Activities.Add(a);
            FilterBank();
        });
        var target = select ?? EditingId;
        if (target is { } id && Activities.FirstOrDefault(a => a.ActivityId == id) is { } item)
        {
            EditingId = null;            // force reopen
            SelectedActivity = item;
        }
        else if (!HasEditor)
        {
            if (Activities.FirstOrDefault() is { } first) SelectedActivity = first;
            else New();
        }
    }

    private async Task OpenAsync(int activityId)
    {
        IsConfirmingDelete = false;
        ActivityDraft? draft = null;
        if (!await RunAsync(async () => draft = await host.RunAsync<ActivityService, ActivityDraft>(a => a.GetAsync(teacher.TeacherId, activityId)), busy: false))
            return;
        EditingId = draft!.ActivityId;
        Title = draft.Title;
        Duration = draft.DurationMinutes?.ToString(CultureInfo.InvariantCulture) ?? "";
        AllowExternalPaste = draft.AllowExternalPaste;
        AllowAutoComplete = draft.AllowAutoComplete;
        _shield = draft.ShieldTrigger;
        ProblemsLocked = draft.ProblemsLocked;
        Problems.Clear();
        foreach (var p in draft.Problems)
        {
            if (_bank.FirstOrDefault(b => b.ProblemId == p.ProblemId) is not { } summary) continue;
            var row = new ActivityProblemRow(summary) { Points = p.Points.ToString("0.##", CultureInfo.InvariantCulture) };
            row.RubricChoices = RubricChoices;
            row.Rubric = RubricChoices.FirstOrDefault(c => c.Value == p.RubricId) ?? RubricChoices[0];
            foreach (var toggle in row.Languages) toggle.IsOn = p.Languages.Contains(toggle.Id);
            AddRow(row);
        }
        Renumber();
        HasEditor = true;
        Notice = ProblemsLocked ? null : Notice;
    }

    [RelayCommand]
    private void New()
    {
        IsConfirmingDelete = false;
        SelectedActivity = null;
        EditingId = null;
        Title = "";
        Duration = "60";
        AllowExternalPaste = AllowAutoComplete = false;
        _shield = ShieldTrigger.OnAccepted;
        ProblemsLocked = false;
        Problems.Clear();
        Renumber();
        HasEditor = true;
        Error = Notice = null;
    }

    [RelayCommand]
    private void Add(ProblemSummary? problem)
    {
        if (problem is null || ProblemsLocked) return;
        if (Problems.Any(p => p.Problem.ProblemId == problem.ProblemId))
        {
            Error = $"{problem.Code} is already in this activity.";
            return;
        }
        Error = null;
        AddRow(new ActivityProblemRow(problem));
        Renumber();
    }

    [RelayCommand]
    private void Remove(ActivityProblemRow? row)
    {
        if (row is null || ProblemsLocked) return;
        Problems.Remove(row);
        Renumber();
    }

    [RelayCommand]
    private void MoveUp(ActivityProblemRow? row) => Move(row, -1);

    [RelayCommand]
    private void MoveDown(ActivityProblemRow? row) => Move(row, +1);

    private void Move(ActivityProblemRow? row, int delta)
    {
        if (row is null || ProblemsLocked) return;
        var index = Problems.IndexOf(row);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Problems.Count) return;
        Problems.Move(index, target);
        Renumber();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        int? minutes = null;
        if (Duration.Trim() is { Length: > 0 } text)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var m))
            {
                Error = "The time limit is a number of minutes (or empty for no limit).";
                return;
            }
            minutes = m;
        }
        var problems = new List<ActivityProblemDraft>();
        foreach (var row in Problems)
        {
            if (ParsePoints(row.Points) is not { } points)
            {
                Error = $"Points for {row.Problem.Code} must be a number.";
                return;
            }
            var on = row.Languages.Where(l => l.IsOn).Select(l => l.Id).ToList();
            problems.Add(new ActivityProblemDraft(row.Problem.ProblemId, points, on.Count == row.Languages.Count ? [] : on, row.Rubric?.Value));
        }

        var draft = new ActivityDraft(EditingId, Title, minutes, AllowExternalPaste, AllowAutoComplete, _shield, problems);
        var id = 0;
        if (await RunAsync(async () => id = await host.RunAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId, draft))))
        {
            var created = EditingId is null;
            EditingId = id;
            await LoadAsync(id);
            Notice = created ? "Activity created. Start it from Session." : "Saved.";
            Changed?.Invoke();
        }
    }

    [RelayCommand]
    private async Task DuplicateAsync()
    {
        if (EditingId is not { } id) return;
        var copy = 0;
        if (await RunAsync(async () => copy = await host.RunAsync<ActivityService, int>(a => a.DuplicateAsync(teacher.TeacherId, id))))
        {
            await LoadAsync(copy);
            Notice = "Copied. The copy can be changed freely.";
            Changed?.Invoke();
        }
    }

    [RelayCommand] private void AskDelete() => IsConfirmingDelete = true;
    [RelayCommand] private void CancelDelete() => IsConfirmingDelete = false;

    [RelayCommand]
    private async Task ConfirmDeleteAsync()
    {
        IsConfirmingDelete = false;
        if (EditingId is not { } id) return;
        if (await RunAsync(() => host.RunAsync<ActivityService>(a => a.DeleteAsync(teacher.TeacherId, id))))
        {
            HasEditor = false;
            EditingId = null;
            await LoadAsync();
            Notice = "Activity deleted.";
            Changed?.Invoke();
        }
    }

    private void AddRow(ActivityProblemRow row)
    {
        if (row.RubricChoices.Count == 0)
        {
            row.RubricChoices = RubricChoices;
            row.Rubric ??= RubricChoices[0];
        }
        row.PropertyChanged += (_, _) => OnPropertyChanged(nameof(TotalText));
        Problems.Add(row);
    }

    private void Renumber()
    {
        for (var i = 0; i < Problems.Count; i++) Problems[i].Number = i + 1;
        OnPropertyChanged(nameof(TotalText));
    }

    /// <summary>The Problems page published, edited or added a problem.</summary>
    public async Task ReloadBankAsync()
    {
        await RunAsync(async () =>
        {
            _bank = await host.RunAsync<ProblemCatalog, List<ProblemSummary>>(c => c.ListAsync());
            FilterBank();
        }, busy: false);
    }

    private void FilterBank()
    {
        var words = BankSearch.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        BankResults.Clear();
        foreach (var p in _bank.Where(p => p.IsPublished && p.Type != ProblemType.PredictOutput)   // drafts can't be used until validated
                     .Where(p => words.All(w => $"{p.Code} {p.Title} {p.TopicCode} {p.TopicTitle} {p.DifficultyName}".Contains(w, StringComparison.OrdinalIgnoreCase))))
            BankResults.Add(p);
    }

    private static decimal? ParsePoints(string text) =>
        decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var p) ? p : null;
}
