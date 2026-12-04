using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using HasaLab.Core.Content;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Student.Models;
using HasaLab.Student.Services;

namespace HasaLab.Student.ViewModels;

/// <summary>One row of the problem list.</summary>
public sealed partial class ProblemRowViewModel(ProblemModel problem, string moduleName, ProblemStatus status) : ObservableObject
{
    public ProblemModel Problem { get; } = problem;
    public int Id => Problem.Id;
    public string Title => Problem.Title;
    public string ModuleName { get; } = moduleName;
    public string TopicLabel => $"{Problem.TopicCode} · {Problem.TopicTitle}";
    public string DifficultyName => Difficulties.Name(Problem.Difficulty);
    public string DifficultyColor => Difficulties.ColorHex(Problem.Difficulty);
    public string LanguagesLabel => string.Join(" · ", LanguageInfo.All.Where(l => Problem.StarterCode.ContainsKey(l.Id)).Select(l => l.Id == LanguageId.JavaScript ? "JS" : l.Name));
    public string KindLabel => Problem.Type == HasaLab.Core.Enums.ProblemType.FillBlanks ? "Fill in" : Problem.UsesHarness ? "Classes" : "Program";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusGlyph), nameof(StatusToolTip), nameof(IsSolved))]
    public partial ProblemStatus Status { get; set; } = status;

    public bool IsSolved => Status == ProblemStatus.Solved;
    public string StatusGlyph => Status switch { ProblemStatus.Solved => "✓", ProblemStatus.Attempted => "◐", _ => "" };
    public string StatusToolTip => Status switch
    {
        ProblemStatus.Solved => "Solved: every sample case passed",
        ProblemStatus.Attempted => "Attempted",
        _ => "Not started",
    };
}

public sealed record FilterOption<T>(string Label, T? Value)
{
    public override string ToString() => Label;
}

/// <summary>
/// FR-S-05: the problem list with status and difficulty badges, filtered by module/track, difficulty,
/// language and a search box, sorted by id or difficulty.
/// </summary>
public sealed partial class ProblemListViewModel : ObservableObject
{
    private readonly List<ProblemRowViewModel> _rows;

    public ProblemListViewModel(IReadOnlyList<ProblemModel> problems, Curriculum? curriculum, ProgressStore progress, string otherModuleName = "Practice")
    {
        string ModuleName(byte id) => curriculum?.FindModule(id)?.Name ?? otherModuleName;
        _rows = problems.Select(p => new ProblemRowViewModel(p, ModuleName(p.ModuleId), progress.Get(p.Id))).ToList();
        progress.Changed += (id, status) =>
        {
            foreach (var row in _rows.Where(r => r.Id == id)) row.Status = status;
            OnPropertyChanged(nameof(ProgressLabel));
        };

        Modules = [new FilterOption<byte?>($"All problems ({_rows.Count})", null),
            .. problems.GroupBy(p => p.ModuleId).OrderBy(g => g.Key)
                .Select(g => new FilterOption<byte?>($"{ModuleName(g.Key)} ({g.Count()})", g.Key))];
        Levels = [new FilterOption<DifficultyLevel?>("All levels", null),
            .. Enum.GetValues<DifficultyLevel>().Where(d => problems.Any(p => p.Difficulty == d))
                .Select(d => new FilterOption<DifficultyLevel?>(Difficulties.Name(d), d))];
        LanguageFilters = [new FilterOption<LanguageId?>("All languages", null),
            .. LanguageInfo.All.Select(l => new FilterOption<LanguageId?>(l.Name, l.Id))];
        Sorts = ["Number", "Difficulty (easy first)", "Difficulty (hard first)"];

        SelectedModule = Modules[0];
        SelectedLevel = Levels[0];
        SelectedLanguageFilter = LanguageFilters[0];
        SelectedSort = Sorts[0];

        View = CollectionViewSource.GetDefaultView(_rows);
        View.Filter = o => o is ProblemRowViewModel row && Matches(row);
        ApplySort();
    }

    public ICollectionView View { get; }
    public IReadOnlyList<FilterOption<byte?>> Modules { get; }
    public IReadOnlyList<FilterOption<DifficultyLevel?>> Levels { get; }
    public IReadOnlyList<FilterOption<LanguageId?>> LanguageFilters { get; }
    public IReadOnlyList<string> Sorts { get; }

    public int TotalCount => _rows.Count;
    public string ProgressLabel => $"{_rows.Count(r => r.IsSolved)} of {_rows.Count} solved";

    [ObservableProperty] public partial string SearchText { get; set; } = "";
    [ObservableProperty] public partial FilterOption<byte?> SelectedModule { get; set; }
    [ObservableProperty] public partial FilterOption<DifficultyLevel?> SelectedLevel { get; set; }
    [ObservableProperty] public partial FilterOption<LanguageId?> SelectedLanguageFilter { get; set; }
    [ObservableProperty] public partial string SelectedSort { get; set; }
    [ObservableProperty] public partial int VisibleCount { get; set; }

    partial void OnSearchTextChanged(string value) => Refresh();
    partial void OnSelectedModuleChanged(FilterOption<byte?> value) => Refresh();
    partial void OnSelectedLevelChanged(FilterOption<DifficultyLevel?> value) => Refresh();
    partial void OnSelectedLanguageFilterChanged(FilterOption<LanguageId?> value) => Refresh();
    partial void OnSelectedSortChanged(string value) => ApplySort();

    private bool Matches(ProblemRowViewModel row)
    {
        var p = row.Problem;
        if (SelectedModule?.Value is { } module && p.ModuleId != module) return false;
        if (SelectedLevel?.Value is { } level && p.Difficulty != level) return false;
        if (SelectedLanguageFilter?.Value is { } language && !p.StarterCode.ContainsKey(language)) return false;
        var q = SearchText.Trim();
        return q.Length == 0
               || p.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
               || p.Code.Equals(q, StringComparison.OrdinalIgnoreCase)
               || p.TopicCode.Equals(q, StringComparison.OrdinalIgnoreCase)
               || p.TopicTitle.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void Refresh()
    {
        if (View is null) return;
        View.Refresh();
        VisibleCount = View.Cast<object>().Count();
    }

    private void ApplySort()
    {
        if (View is null) return;
        using (View.DeferRefresh())
        {
            View.SortDescriptions.Clear();
            switch (SelectedSort)
            {
                case "Difficulty (easy first)":
                    View.SortDescriptions.Add(new SortDescription("Problem.Difficulty", ListSortDirection.Ascending));
                    break;
                case "Difficulty (hard first)":
                    View.SortDescriptions.Add(new SortDescription("Problem.Difficulty", ListSortDirection.Descending));
                    break;
            }
            View.SortDescriptions.Add(new SortDescription("Problem.SortOrder", ListSortDirection.Ascending));   // activity order
            View.SortDescriptions.Add(new SortDescription(nameof(ProblemRowViewModel.Id), ListSortDirection.Ascending));
        }
        VisibleCount = View.Cast<object>().Count();
    }
}
