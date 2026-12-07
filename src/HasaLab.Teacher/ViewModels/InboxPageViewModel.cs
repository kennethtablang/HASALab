using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Hub.Teaching;
using HasaLab.Protocol;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A clarification request in the inbox.</summary>
public sealed record InboxRow(ClarificationItem Item, string When, bool IsOpen)
{
    public string Title => $"{Item.StudentName} · {Item.ProblemTitle}";
    public string Context => $"{Item.ActivityTitle} · {When}";
}

/// <summary>FR-T-35: students' questions about returned work, unanswered first; the reply reaches the student's My Work.</summary>
public sealed partial class InboxPageViewModel(ConsoleHost host, TeacherContext teacher) : PageViewModel
{
    /// <summary>Raised when the number of unanswered questions may have changed (the nav badge).</summary>
    public event Action<int>? UnansweredChanged;

    public ObservableCollection<InboxRow> Items { get; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSelection))] public partial InboxRow? Selected { get; set; }
    [ObservableProperty] public partial string Reply { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    public bool HasSelection => Selected is not null;
    public int MaxReply => ClarificationLimits.MaxMessageChars;

    public async Task LoadAsync()
    {
        List<ClarificationItem>? items = null;
        if (!await RunAsync(async () => items = await host.RunAsync<ReviewService, List<ClarificationItem>>(r => r.InboxAsync(teacher.TeacherId)), busy: false))
            return;
        var keep = Selected?.Item.ClarificationId;
        var draft = Reply;   // a new question reloads the list; the answer being typed must survive it
        Items.Clear();
        foreach (var i in items!) Items.Add(new InboxRow(i, i.CreatedAt.ToLocalTime().ToString("MMM d, h:mm tt"), i.RepliedAt is null));
        var open = items.Count(i => i.RepliedAt is null);
        Summary = items.Count == 0 ? "No questions yet. Students can ask about work you returned (My Work → Request clarification)."
            : $"{open} waiting for your answer · {items.Count - open} answered";
        Selected = Items.FirstOrDefault(i => i.Item.ClarificationId == keep) ?? Items.FirstOrDefault(i => i.IsOpen);
        if (keep is not null && Selected?.Item.ClarificationId == keep && Selected.IsOpen) Reply = draft;
        UnansweredChanged?.Invoke(open);
    }

    partial void OnSelectedChanged(InboxRow? value) => Reply = value?.Item.Reply ?? "";

    [RelayCommand]
    private async Task SendAsync()
    {
        if (Selected is not { } row) return;
        if (await RunAsync(() => host.RunAsync<ReviewService>(r => r.ReplyAsync(teacher.TeacherId, row.Item.ClarificationId, Reply))))
        {
            Notice = $"Reply sent to {row.Item.StudentName}.";
            Selected = null;
            await LoadAsync();
        }
    }
}
