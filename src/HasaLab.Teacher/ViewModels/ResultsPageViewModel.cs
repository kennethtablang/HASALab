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

/// <summary>FR-T-19, FR-T-23: per-session gradebook (best score counts) and CSV export.</summary>
public sealed partial class ResultsPageViewModel(ConsoleHost host, TeacherContext teacher) : PageViewModel
{
    private Gradebook? _book;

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
        var name = $"{_book.Session.ActivityTitle} {_book.Session.SectionCode} {(_book.Session.StartedAt ?? DateTime.UtcNow).ToLocalTime():yyyy-MM-dd}";
        foreach (var bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '-');
        if (PickSaveFile?.Invoke(name + ".csv") is not { } path) return;
        if (await RunAsync(() => File.WriteAllTextAsync(path, _book.ToCsv(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))))   // BOM: Excel reads UTF-8 names
            Notice = $"Saved {Path.GetFileName(path)}.";
    }
}
