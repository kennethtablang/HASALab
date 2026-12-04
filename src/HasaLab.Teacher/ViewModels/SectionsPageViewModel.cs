using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Teaching;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

/// <summary>A class-list row with its account actions (FR-T-26).</summary>
public sealed record RosterItem(RosterRow Row)
{
    public string Account => Row.Username is null ? "Not registered" : Row.Status switch
    {
        AccountStatus.Pending => $"{Row.Username} · waiting for approval",
        AccountStatus.Locked => $"{Row.Username} · locked",
        AccountStatus.Disabled => $"{Row.Username} · disabled",
        _ => Row.MustChangePassword ? $"{Row.Username} · must change password" : Row.Username,
    };

    public bool HasAccount => Row.UserId is not null && Row.Status != AccountStatus.Pending;
    public bool IsLocked => Row.Status == AccountStatus.Locked;
    public bool IsDisabled => Row.Status == AccountStatus.Disabled;
    public string DisableLabel => IsDisabled ? "Enable" : "Disable";
}

/// <summary>Sections, enrollment codes, class-list import, approvals and account actions (FR-T-02, FR-T-24..26).</summary>
public sealed partial class SectionsPageViewModel(ConsoleHost host, TeacherContext teacher) : PageViewModel
{
    public event Action<string, string, string>? ShowCodeRequested;   // title, code, subtitle
    /// <summary>Asks the window for a class-list file (returns its path, or null).</summary>
    public Func<string?>? PickClassListFile { get; set; }

    public ObservableCollection<SectionSummary> Sections { get; } = [];
    public ObservableCollection<RosterItem> Roster { get; } = [];
    public ObservableCollection<PendingRegistration> Pending { get; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSection))]
    public partial SectionSummary? SelectedSection { get; set; }

    public bool HasSection => SelectedSection is not null;

    [ObservableProperty] public partial bool IsCreating { get; set; }
    [ObservableProperty] public partial string NewCode { get; set; } = "";
    [ObservableProperty] public partial string NewCourse { get; set; } = "";
    [ObservableProperty] public partial string NewSchoolYear { get; set; } = DefaultSchoolYear();
    [ObservableProperty] public partial byte NewTerm { get; set; } = 1;
    public IReadOnlyList<byte> Terms { get; } = [1, 2, 3];

    partial void OnSelectedSectionChanged(SectionSummary? value)
    {
        if (value is not null) _ = LoadSectionAsync(value.SectionId);
    }

    public async Task LoadAsync(int? select = null)
    {
        await RunAsync(async () =>
        {
            var sections = await host.RunAsync<ClassroomService, List<SectionSummary>>(c => c.ListSectionsAsync(teacher.TeacherId));
            var keep = select ?? SelectedSection?.SectionId;
            Sections.Clear();
            foreach (var s in sections) Sections.Add(s);
            SelectedSection = Sections.FirstOrDefault(s => s.SectionId == keep) ?? Sections.FirstOrDefault();
            IsCreating = Sections.Count == 0;
        });
    }

    private async Task LoadSectionAsync(int sectionId)
    {
        await RunAsync(async () =>
        {
            var roster = await host.RunAsync<ClassroomService, List<RosterRow>>(c => c.RosterAsync(teacher.TeacherId, sectionId));
            var pending = await host.RunAsync<AccountService, List<PendingRegistration>>(a => a.GetPendingAsync(teacher.TeacherId));
            Roster.Clear();
            foreach (var r in roster.Where(r => r.Status != AccountStatus.Pending)) Roster.Add(new RosterItem(r));
            Pending.Clear();
            foreach (var p in pending.Where(p => p.SectionCode == SelectedSection?.Code)) Pending.Add(p);
        }, busy: false);
    }

    private async Task ReloadAsync(string? notice = null)
    {
        var id = SelectedSection?.SectionId;
        await LoadAsync(id);
        if (id is { } sectionId) await LoadSectionAsync(sectionId);
        if (notice is not null) Notice = notice;
    }

    [RelayCommand] private void ShowCreate() => IsCreating = true;
    [RelayCommand] private void CancelCreate() => IsCreating = Sections.Count == 0;

    [RelayCommand]
    private async Task CreateAsync()
    {
        Section? created = null;
        if (await RunAsync(async () => created = await host.RunAsync<AccountService, Section>(a =>
                a.CreateSectionAsync(teacher.TeacherId, NewCode.Trim(), NewCourse.Trim(), NewSchoolYear.Trim(), NewTerm))))
        {
            IsCreating = false;
            NewCode = NewCourse = "";
            await LoadAsync(created!.SectionId);
            Notice = $"Section {created.Code} created. Students register with enrollment code {created.EnrollmentCode}.";
        }
    }

    [RelayCommand]
    private void ShowEnrollmentCode()
    {
        if (SelectedSection is { } s)
            ShowCodeRequested?.Invoke($"Register for {s.Code} · {s.CourseCode}", s.EnrollmentCode,
                "Open HASA Student → Sign in → Create your account, and type this enrollment code.");
    }

    [RelayCommand]
    private async Task RegenerateCodeAsync()
    {
        if (SelectedSection is not { } s) return;
        string? code = null;
        if (await RunAsync(async () => code = await host.RunAsync<AccountService, string>(a => a.RegenerateEnrollmentCodeAsync(teacher.TeacherId, s.SectionId))))
            await ReloadAsync($"New enrollment code: {code}. The old one no longer works.");
    }

    [RelayCommand]
    private async Task ToggleEnrollmentAsync()
    {
        if (SelectedSection is not { } s) return;
        if (await RunAsync(() => host.RunAsync<AccountService>(a => a.SetEnrollmentOpenAsync(teacher.TeacherId, s.SectionId, !s.EnrollmentOpen))))
            await ReloadAsync(s.EnrollmentOpen ? "Registration closed: the enrollment code no longer works." : "Registration open.");
    }

    [RelayCommand]
    private async Task ImportClassListAsync()
    {
        if (SelectedSection is not { } s || PickClassListFile?.Invoke() is not { } path) return;
        await RunAsync(async () =>
        {
            var parsed = ClassListCsv.Parse(await File.ReadAllTextAsync(path));
            if (parsed.Rows.Count == 0)
                throw new InvalidOperationException("No students were found in that file. " + string.Join(" ", parsed.Problems.Take(3)));
            var result = await host.RunAsync<AccountService, ClassListImportResult>(a => a.ImportClassListAsync(teacher.TeacherId, s.SectionId, parsed.Rows));
            await ReloadAsync();
            Notice = $"Class list: {result.Added} added, {result.Updated} updated" +
                     (result.ActivatedRegistrations > 0 ? $", {result.ActivatedRegistrations} waiting registration(s) activated" : "") + "." +
                     (parsed.Problems.Count > 0 ? $" Skipped: {string.Join("; ", parsed.Problems.Take(5))}" : "");
        });
    }

    [RelayCommand]
    private async Task ApproveAsync(PendingRegistration? p)
    {
        if (p is not null && await RunAsync(() => host.RunAsync<AccountService>(a => a.ApproveAsync(teacher.TeacherId, p.UserId)), busy: false))
            await ReloadAsync($"Approved {p.Name} ({p.Username}).");
    }

    [RelayCommand]
    private async Task RejectAsync(PendingRegistration? p)
    {
        if (p is not null && await RunAsync(() => host.RunAsync<AccountService>(a => a.RejectAsync(teacher.TeacherId, p.UserId)), busy: false))
            await ReloadAsync($"Rejected the registration of {p.Name} ({p.Username}).");
    }

    [RelayCommand]
    private async Task ResetPasswordAsync(RosterItem? item)
    {
        if (item?.Row.UserId is not { } userId) return;
        string? temporary = null;
        if (await RunAsync(async () => temporary = await host.RunAsync<AccountService, string>(a => a.ResetPasswordAsync(teacher.TeacherId, userId)), busy: false))
            await ReloadAsync($"Temporary password for {item.Row.Name}: {temporary}  (they must choose a new one when they sign in)");
    }

    [RelayCommand]
    private async Task UnlockAsync(RosterItem? item)
    {
        if (item?.Row.UserId is not { } userId) return;
        if (await RunAsync(() => host.RunAsync<AccountService>(a => a.UnlockAsync(teacher.TeacherId, userId)), busy: false))
            await ReloadAsync($"Unlocked {item.Row.Name}.");
    }

    [RelayCommand]
    private async Task ToggleDisabledAsync(RosterItem? item)
    {
        if (item?.Row.UserId is not { } userId) return;
        if (await RunAsync(() => host.RunAsync<AccountService>(a => a.SetDisabledAsync(teacher.TeacherId, userId, !item.IsDisabled)), busy: false))
            await ReloadAsync(item.IsDisabled ? $"Enabled {item.Row.Name}." : $"Disabled {item.Row.Name}: they can't sign in.");
    }

    private static string DefaultSchoolYear()
    {
        var today = DateTime.Today;
        var start = today.Month >= 6 ? today.Year : today.Year - 1;   // Philippine school year starts around June–August
        return $"{start}-{start + 1}";
    }
}
