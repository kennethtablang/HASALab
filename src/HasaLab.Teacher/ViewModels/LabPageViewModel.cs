using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Teaching;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A Teacher Invite Code on the Lab page.</summary>
public sealed record InviteRow(TeacherInviteInfo Invite, bool IsExpired)
{
    public string Code => Invite.Code;
    public string Expires => Invite.ExpiresAt.ToLocalTime().ToString("MMM d, yyyy h:mm tt", CultureInfo.CurrentCulture);
    public string State => Invite.UsedBy is { } who ? $"Used by {who}" : IsExpired ? "Expired" : "Waiting to be used";
    public bool CanRevoke => !Invite.IsUsed && !IsExpired;
}

/// <summary>A difficulty level being edited (FR-T-03a).</summary>
public sealed partial class DifficultyRow(DifficultyOption level) : ObservableObject
{
    public DifficultyLevel Level { get; } = level.Level;
    public string LevelLabel => $"Level {(byte)Level}";
    [ObservableProperty] public partial string Name { get; set; } = level.Name;
    [ObservableProperty] public partial string ColorHex { get; set; } = level.ColorHex;
    [ObservableProperty] public partial string Points { get; set; } = level.DefaultPoints.ToString("0.##", CultureInfo.CurrentCulture);
    [ObservableProperty] public partial string TimeLimitMs { get; set; } = level.DefaultTimeLimitMs.ToString(CultureInfo.CurrentCulture);
}

public sealed record InviteLength(string Label, TimeSpan Span)
{
    public override string ToString() => Label;   // the closed ComboBox shows the item's text
}

/// <summary>
/// Lab-wide settings: the lab's teachers and Teacher Invite Codes (FR-T-27, §3.2), and the difficulty levels' names,
/// colours, default points and default time limits (FR-T-03a).
/// </summary>
public sealed partial class LabPageViewModel(ConsoleHost host, TeacherContext teacher) : PageViewModel
{
    /// <summary>Difficulty settings changed: the problem bank and activity builder reload them.</summary>
    public event Action? DifficultiesChanged;

    public ObservableCollection<TeacherInfo> Teachers { get; } = [];
    public ObservableCollection<InviteRow> Invites { get; } = [];
    public ObservableCollection<DifficultyRow> Levels { get; } = [];

    public IReadOnlyList<InviteLength> InviteLengths { get; } =
        [new("1 day", TimeSpan.FromDays(1)), new("7 days", TimeSpan.FromDays(7)), new("30 days", TimeSpan.FromDays(30))];

    [ObservableProperty] public partial InviteLength SelectedInviteLength { get; set; } = null!;

    /// <summary>The code just made, shown until the page is left (it can still be read in the list).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasNewInvite))] public partial string? NewInviteCode { get; set; }
    [ObservableProperty] public partial string? NewInviteDetail { get; set; }
    public bool HasNewInvite => NewInviteCode is not null;

    public async Task LoadAsync()
    {
        SelectedInviteLength ??= InviteLengths[1];
        List<TeacherInfo>? teachers = null;
        List<TeacherInviteInfo>? invites = null;
        List<DifficultyOption>? levels = null;
        if (!await RunAsync(async () =>
            {
                teachers = await host.RunAsync<AccountService, List<TeacherInfo>>(a => a.TeachersAsync());
                invites = await host.RunAsync<AccountService, List<TeacherInviteInfo>>(a => a.TeacherInvitesAsync(teacher.TeacherId));
                levels = await host.RunAsync<ProblemEditor, List<DifficultyOption>>(e => e.DifficultiesAsync());
            }, busy: false))
            return;
        Teachers.Clear();
        foreach (var t in teachers!) Teachers.Add(t);
        Invites.Clear();
        var now = DateTime.UtcNow;
        foreach (var i in invites!) Invites.Add(new InviteRow(i, i.ExpiresAt <= now));
        Levels.Clear();
        foreach (var l in levels!) Levels.Add(new DifficultyRow(l));
    }

    [RelayCommand]
    private async Task NewInviteAsync()
    {
        string? code = null;
        var length = SelectedInviteLength ?? InviteLengths[1];
        if (!await RunAsync(async () => code = await host.RunAsync<AccountService, string>(a => a.CreateTeacherInviteAsync(teacher.TeacherId, length.Span)))) return;
        NewInviteCode = code;
        NewInviteDetail = $"Single use, valid for {length.Label} (until {(DateTime.Now + length.Span):MMM d, h:mm tt}). The new teacher enters it on HASA Console's sign-in screen → Create a teacher account.";
        await LoadAsync();
    }

    [RelayCommand]
    private void CopyInvite()
    {
        if (NewInviteCode is null) return;
        try
        {
            System.Windows.Clipboard.SetText(NewInviteCode);
            Notice = "Invite code copied.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Error = "The clipboard is busy. Select the code and copy it by hand.";
        }
    }

    [RelayCommand]
    private async Task RevokeAsync(InviteRow? row)
    {
        if (row is null) return;
        if (await RunAsync(() => host.RunAsync<AccountService>(a => a.RevokeTeacherInviteAsync(teacher.TeacherId, row.Code))))
        {
            if (NewInviteCode == row.Code) NewInviteCode = null;
            Notice = $"Invite {row.Code} withdrawn; it can no longer be used.";
            await LoadAsync();
        }
    }

    [RelayCommand]
    private async Task SaveLevelsAsync()
    {
        var levels = new List<DifficultyOption>();
        foreach (var row in Levels)
        {
            if (!decimal.TryParse(row.Points, NumberStyles.Number, CultureInfo.CurrentCulture, out var points))
            {
                Error = $"{row.LevelLabel}: the default points must be a number.";
                return;
            }
            if (!int.TryParse(row.TimeLimitMs, NumberStyles.Integer, CultureInfo.CurrentCulture, out var time))
            {
                Error = $"{row.LevelLabel}: the default time limit must be a whole number of milliseconds.";
                return;
            }
            levels.Add(new DifficultyOption(row.Level, row.Name, row.ColorHex.Trim(), points, time));
        }
        if (await RunAsync(() => host.RunAsync<ProblemEditor>(e => e.SaveDifficultiesAsync(levels))))
        {
            Notice = "Difficulty levels saved. New problems and newly added activity problems use these defaults; existing ones keep theirs.";
            await LoadAsync();
            DifficultiesChanged?.Invoke();
        }
    }

    [RelayCommand]
    private void RestoreDefaultLevels()
    {
        Levels.Clear();
        foreach (var d in HasaLab.Data.Seed.LookupSeed.Difficulties.OrderBy(d => d.DifficultyId))
            Levels.Add(new DifficultyRow(new DifficultyOption(d.DifficultyId, d.Name, d.ColorHex, d.DefaultPoints, d.DefaultTimeLimitMs)));
        Notice = "The built-in defaults are filled in. Press Save to use them.";
    }
}
