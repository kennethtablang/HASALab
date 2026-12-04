using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Languages;
using HasaLab.Core.Updates;
using HasaLab.Judge;
using HasaLab.Mentor;
using HasaLab.Student.Services;

namespace HasaLab.Student.ViewModels;

public sealed record CompilerStatus(string Name, bool IsInstalled)
{
    public string State => IsInstalled ? "Installed" : "Missing";
}

/// <summary>
/// The ⓘ Info panel in the title bar: version and system information, the update checker (§18.3) and the
/// HASA Mentor status. Updates are also checked automatically in the background.
/// </summary>
public sealed partial class AboutViewModel : ObservableObject
{
    private readonly UpdateService _updates;
    private UpdateManifest? _available;
    private CancellationTokenSource? _autoCheck;

    public AboutViewModel(UpdateService updates, StudentSettings settings, JudgeEngine engine, MentorRouter mentor, string contentLabel)
    {
        _updates = updates;
        UpdateFeed = settings.UpdateFeed ?? "";
        AutoCheckForUpdates = settings.AutoCheckForUpdates;
        CheckInterval = TimeSpan.FromHours(Math.Clamp(settings.UpdateCheckIntervalHours, 0.25, 168));
        var available = engine.Runners.AvailableLanguages.ToHashSet();
        Compilers = LanguageInfo.All.Select(l => new CompilerStatus(l.Name, available.Contains(l.Id))).ToList();
        ContentLabel = contentLabel;
        MentorLabel = mentor.IsAvailable ? mentor.Name : mentor.Settings.Mode == MentorMode.Off ? "Turned off" : "Not set up on this computer";
        MentorDetail = mentor.Settings.Mode switch
        {
            MentorMode.Off => "Compile and runtime errors are still marked on their lines.",
            MentorMode.Cloud => $"Paid cloud AI. Feedback in {mentor.Settings.FeedbackLanguage}. AI hints are for practice; they never decide grades.",
            MentorMode.Auto => $"Free open-source AI on the lab's own computers; paid cloud AI only as a backup. Feedback in {mentor.Settings.FeedbackLanguage}. Hints never decide grades.",
            _ => $"Free and open source: it runs on the lab's own computers, with no internet, account or fees. Feedback in {mentor.Settings.FeedbackLanguage}. Hints never decide grades.",
        };
        UpdateStatus = _updates.Feed is null ? "No update source is set." : "Not checked yet.";
    }

    public string AppVersion => UpdateService.CurrentVersionText;
    public string RuntimeLabel => $"{RuntimeInformation.FrameworkDescription} · {RuntimeInformation.OSDescription}";
    public IReadOnlyList<CompilerStatus> Compilers { get; }
    public string CompilersLabel => $"{Compilers.Count(c => c.IsInstalled)} of {Compilers.Count} built-in compilers installed";
    public string ContentLabel { get; }
    public string MentorLabel { get; }
    public string MentorDetail { get; }
    public TimeSpan CheckInterval { get; }

    /// <summary>Asks the window to close so the installer can replace the app's files.</summary>
    public event Action? ShutdownRequested;

    /// <summary>Raised when a background check finds a newer version (the shell shows a banner).</summary>
    public event Action<UpdateManifest>? UpdateFound;

    [ObservableProperty] public partial bool IsOpen { get; set; }
    [ObservableProperty] public partial string UpdateFeed { get; set; }
    [ObservableProperty] public partial bool AutoCheckForUpdates { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand), nameof(InstallUpdateCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty] public partial string UpdateStatus { get; set; }
    [ObservableProperty] public partial bool UpdateFailed { get; set; }

    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool IsUpdateAvailable { get; set; }

    [ObservableProperty] public partial string? AvailableVersion { get; set; }
    [ObservableProperty] public partial string? ReleaseNotes { get; set; }
    [ObservableProperty] public partial bool IsDownloading { get; set; }
    [ObservableProperty] public partial double DownloadProgress { get; set; }

    /// <summary>Installing replaces the app's files and restarts it, so it waits until the live session ends (§18.3).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanInstallNow)), NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool IsSessionRunning { get; set; }

    public bool CanInstallNow => !IsSessionRunning;

    partial void OnAutoCheckForUpdatesChanged(bool value)
    {
        TrySave("autoCheckForUpdates", value);
        if (value) StartAutoCheck();
        else _autoCheck?.Cancel();
    }

    [RelayCommand]
    private void Toggle() => IsOpen = !IsOpen;

    [RelayCommand]
    private async Task SaveFeedAsync()
    {
        TrySave("updateFeed", string.IsNullOrWhiteSpace(UpdateFeed) ? null : UpdateFeed.Trim());
        await CheckAsync(userInitiated: true);
    }

    private bool CanCheck() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private Task CheckForUpdatesAsync() => CheckAsync(userInitiated: true);

    /// <summary>Checks once after startup, then every <see cref="CheckInterval"/> while the app is open.</summary>
    public void StartAutoCheck()
    {
        _autoCheck?.Cancel();
        if (!AutoCheckForUpdates || _updates.Feed is null) return;
        var cts = _autoCheck = new CancellationTokenSource();
        _ = Loop();

        async Task Loop()
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(8), cts.Token);
                while (!cts.IsCancellationRequested)
                {
                    if (!IsBusy) await CheckAsync(userInitiated: false);
                    await Task.Delay(CheckInterval, cts.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    private async Task CheckAsync(bool userInitiated)
    {
        IsBusy = true;
        UpdateFailed = false;
        UpdateStatus = "Checking for updates…";
        try
        {
            var result = await _updates.CheckAsync();
            var time = result.CheckedAt.ToString("h:mm tt");
            switch (result.Status)
            {
                case UpdateCheckStatus.NoSource:
                    UpdateStatus = "No update source is set. Enter the address your instructor gave you.";
                    break;
                case UpdateCheckStatus.UpToDate:
                    IsUpdateAvailable = false;
                    UpdateStatus = $"You're up to date (version {AppVersion}). Checked at {time}.";
                    break;
                case UpdateCheckStatus.Available:
                    var isNew = _available?.Version != result.Manifest!.Version;
                    _available = result.Manifest;
                    AvailableVersion = result.Manifest.Version;
                    ReleaseNotes = string.IsNullOrWhiteSpace(result.Manifest.Notes) ? null : result.Manifest.Notes.Trim();
                    IsUpdateAvailable = true;
                    UpdateStatus = result.Manifest.IsRequiredFor(UpdateService.CurrentVersion)
                        ? $"Version {result.Manifest.Version} is required. Install it before your next session."
                        : $"Version {result.Manifest.Version} is available. Checked at {time}.";
                    if (isNew && !userInitiated) UpdateFound?.Invoke(result.Manifest);
                    break;
                default:
                    UpdateFailed = true;
                    UpdateStatus = $"Couldn't check for updates: {result.Error}";
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanInstall() => IsUpdateAvailable && !IsBusy && CanInstallNow;

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallUpdateAsync()
    {
        if (_available is not { } manifest) return;
        IsBusy = true;
        IsDownloading = true;
        UpdateFailed = false;
        DownloadProgress = 0;
        UpdateStatus = $"Downloading version {manifest.Version}…";
        try
        {
            var package = await _updates.DownloadAsync(manifest, new Progress<double>(p => DownloadProgress = p));
            UpdateStatus = "Installing… HASA Student will restart.";
            UpdateService.StartInstall(package);
            ShutdownRequested?.Invoke();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or HttpRequestException
                                       or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            UpdateFailed = true;
            UpdateStatus = e is System.ComponentModel.Win32Exception
                ? "The update was cancelled (administrator permission is needed to install it)."
                : $"The update couldn't be installed: {e.Message}";
        }
        finally
        {
            IsDownloading = false;
            IsBusy = false;
        }
    }

    private static void TrySave(string property, JsonNode? value)
    {
        try
        {
            StudentSettings.SaveUserValue(property, value);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience; failing to save must not break the panel.
        }
    }
}
