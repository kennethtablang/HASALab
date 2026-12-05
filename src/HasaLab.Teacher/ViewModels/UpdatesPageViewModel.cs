using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Hub.Teaching;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A student PC on the Updates page.</summary>
public sealed record UpdatePcRow(LabPc Pc)
{
    public string Version => Pc.Version ?? "unknown";
    public string State => Pc.UpToDate ? "Up to date" : Pc.InSession ? "In a session: waits until it ends" : "Needs the update";
}

/// <summary>
/// §18.3 lab-wide updates (Phase 12): the folder HASA Student updates are published to (served at <c>/update/</c>), the
/// student PCs connected now with their versions, and *Push update to the lab*. HASA Guard on each PC checks the
/// publisher's signature and installs it; PCs in a session are skipped.
/// </summary>
public sealed partial class UpdatesPageViewModel(ConsoleHost host) : PageViewModel
{
    public Func<string?>? PickFolder { get; init; }

    public ObservableCollection<UpdatePcRow> Pcs { get; } = [];
    [ObservableProperty] public partial string FeedFolder { get; set; } = "";
    [ObservableProperty] public partial string? Problem { get; set; }
    [ObservableProperty] public partial string? FeedVersion { get; set; }
    [ObservableProperty] public partial string? FeedDetail { get; set; }
    [ObservableProperty] public partial string? ReleaseNotes { get; set; }
    [ObservableProperty] public partial string PcSummary { get; set; } = "";

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(PushCommand))]
    public partial bool CanPush { get; set; }

    public string FeedAddress => host.UpdateFeedText;

    public async Task LoadAsync()
    {
        LabUpdateStatus? status = null;
        if (!await RunAsync(async () => status = await host.RunAsync<LabUpdateService, LabUpdateStatus>(u => u.StatusAsync()), busy: false)) return;
        FeedFolder = status!.FeedFolder ?? "";
        Problem = status.Problem;
        FeedVersion = status.Feed is { } f ? $"HASA Student {f.Version}" : null;
        FeedDetail = status.Feed is { } d ? $"Published {d.Published.ToLocalTime():MMM d, yyyy h:mm tt} · {d.Package}{(d.Signed ? " · signed" : "")}" : null;
        ReleaseNotes = status.Feed?.Notes;
        Pcs.Clear();
        foreach (var pc in status.Pcs) Pcs.Add(new UpdatePcRow(pc));
        var behind = status.Pcs.Count(p => !p.UpToDate);
        PcSummary = status.Pcs.Count == 0 ? "No student PCs are connected right now. PCs get the update when a student signs in and you push again."
            : status.Feed is null ? $"{status.Pcs.Count} student PC(s) connected."
            : $"{status.Pcs.Count} student PC(s) connected · {behind} need the update · {status.Pcs.Count(p => p.InSession)} in a session";
        CanPush = status.Feed is not null && status.Problem is null && behind > 0;
    }

    [RelayCommand]
    private async Task BrowseAsync()
    {
        if (PickFolder?.Invoke() is not { } folder) return;
        FeedFolder = folder;
        await SaveFolderAsync();
    }

    [RelayCommand]
    private async Task SaveFolderAsync()
    {
        if (await RunAsync(() => host.RunAsync<LabUpdateService>(u => u.SetFeedFolderAsync(FeedFolder))))
        {
            Notice = string.IsNullOrWhiteSpace(FeedFolder) ? "Update folder cleared." : "Update folder saved.";
            await LoadAsync();
        }
    }

    [RelayCommand]
    private Task RefreshAsync()
    {
        Notice = null;
        return LoadAsync();
    }

    [RelayCommand(CanExecute = nameof(CanPush))]
    private async Task PushAsync()
    {
        PushResult? result = null;
        if (!await RunAsync(async () => result = await host.RunAsync<LabUpdateService, PushResult>(u => u.PushAsync()))) return;
        Notice = result!.Sent == 0 ? "No PC needed the update right now."
            : $"Sent to {result.Sent} PC(s). HASA Guard on each checks the update's signature, installs it and restarts HASA Student."
              + (result.InSession > 0 ? $" {result.InSession} PC(s) in a session were skipped: push again after it ends." : "");
        await LoadAsync();
    }
}
