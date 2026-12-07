using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HasaLab.Data;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Teaching;
using HasaLab.Mentor;
using HasaLab.Teacher.Services;

namespace HasaLab.Teacher.ViewModels;

/// <summary>One criterion row in the rubric editor.</summary>
public sealed partial class CriterionRow(RubricCriterionDraft c) : ObservableObject
{
    [ObservableProperty] public partial string Name { get; set; } = c.Name;
    [ObservableProperty] public partial string Description { get; set; } = c.Description;
    [ObservableProperty] public partial string MaxPoints { get; set; } = c.MaxPoints.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// HASA Console's AI page: AI settings (FR-T-29), the Rubric Builder (FR-T-28) and the AI usage dashboard (FR-T-36).
/// The free local AI is the default; no API key is ever entered or stored here.
/// </summary>
public sealed partial class AiPageViewModel(ConsoleHost host, TeacherContext teacher) : PageViewModel
{
    // ── Settings (FR-T-29) ─────────────────────────────────────────────────────────────

    public IReadOnlyList<Choice<MentorMode>> Modes { get; } =
    [
        new(MentorMode.Local, "Free local AI only (default, never costs money)"),
        new(MentorMode.Auto, "Free local AI first, paid cloud AI as a backup"),
        new(MentorMode.Cloud, "Paid cloud AI only"),
        new(MentorMode.Off, "Off (grade without AI)"),
    ];

    public IReadOnlyList<Choice<EvaluationTrigger>> Triggers { get; } =
    [
        new(EvaluationTrigger.AfterSession, "After the session ends (default)"),
        new(EvaluationTrigger.OnAccepted, "On each Accepted submission"),
        new(EvaluationTrigger.Manual, "Only when I ask (Results › AI evaluation)"),
    ];

    public IReadOnlyList<string> FeedbackLanguages { get; } = AiSettings.FeedbackLanguages;

    [ObservableProperty] public partial Choice<MentorMode>? Mode { get; set; }
    [ObservableProperty] public partial Choice<EvaluationTrigger>? Trigger { get; set; }
    [ObservableProperty] public partial string LocalEndpoint { get; set; } = MentorSettings.DefaultLocalEndpoint;
    [ObservableProperty] public partial string LocalModel { get; set; } = MentorSettings.DefaultLocalModel;
    [ObservableProperty] public partial string CloudModel { get; set; } = "";
    [ObservableProperty] public partial string FeedbackLanguage { get; set; } = "English";
    [ObservableProperty] public partial string CorrectnessPercent { get; set; } = "70";
    [ObservableProperty] public partial bool QualityNeedsPassedTest { get; set; } = true;
    [ObservableProperty] public partial bool AllowPracticeHints { get; set; } = true;
    [ObservableProperty] public partial string LocalStatus { get; set; } = "";
    [ObservableProperty] public partial string CloudStatus { get; set; } = "";

    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var s = await host.RunAsync<HasaLabDbContext, AiSettings>(db => AiSettings.LoadAsync(db));
            Mode = Modes.First(m => m.Value == s.Mode);
            Trigger = Triggers.First(t => t.Value == s.Trigger);
            LocalEndpoint = s.LocalEndpoint;
            LocalModel = s.LocalModel;
            CloudModel = s.CloudModel ?? "";
            FeedbackLanguage = s.FeedbackLanguage;
            CorrectnessPercent = (s.CorrectnessWeight * 100).ToString("0", CultureInfo.InvariantCulture);
            QualityNeedsPassedTest = s.QualityNeedsPassedTest;
            AllowPracticeHints = s.AllowPracticeHints;
            CloudStatus = MentorSettings.CloudCredentialsLikelyPresent()
                ? "Cloud AI credentials were found on this PC (Anthropic SDK). They're used only in Auto (as a backup) or Cloud mode."
                : "No cloud AI credentials on this PC. That's fine: the free local AI needs none. HASA Lab never stores an API key.";
            await LoadRubricsAsync();
            await LoadUsageAsync();
        });
        _ = CheckLocalAsync();
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        // Whole percents: reviews store the weight with 2 decimals (0.70), and every score is worked out from that.
        if (!decimal.TryParse(CorrectnessPercent, NumberStyles.Number, CultureInfo.InvariantCulture, out var percent) || percent is < 0 or > 100
            || decimal.Truncate(percent) != percent)
        {
            Error = "Correctness weight is a whole percentage from 0 to 100 (quality gets the rest).";
            return;
        }
        var settings = new AiSettings(Mode?.Value ?? MentorMode.Local, LocalEndpoint, LocalModel, CloudModel, FeedbackLanguage,
            Trigger?.Value ?? EvaluationTrigger.AfterSession, percent / 100m, QualityNeedsPassedTest, AllowPracticeHints);
        if (await RunAsync(() => host.RunAsync<HasaLabDbContext, AiSettings>(db => AiSettings.SaveAsync(db, settings))))
        {
            Notice = "AI settings saved.";
            _ = CheckLocalAsync();
        }
    }

    /// <summary>Is the free local AI answering at the address given?</summary>
    [RelayCommand]
    private async Task CheckLocalAsync()
    {
        if (!Uri.TryCreate(LocalEndpoint.EndsWith('/') ? LocalEndpoint : LocalEndpoint + "/", UriKind.Absolute, out var uri))
        {
            LocalStatus = "Not a valid address.";
            return;
        }
        LocalStatus = "Checking…";
        var ok = await new OllamaMentor(uri, LocalModel).IsReachableAsync();
        LocalStatus = ok
            ? $"✓ The free AI answers at {uri.Authority}."
            : $"The free AI doesn't answer at {uri.Authority}. Run tools\\Install-FreeAI.ps1 on that PC (once, with internet), then start Ollama. Evaluations wait in the queue until it answers.";
    }

    // ── Rubrics (FR-T-28) ──────────────────────────────────────────────────────────────

    public ObservableCollection<RubricSummary> Rubrics { get; } = [];
    public ObservableCollection<CriterionRow> Criteria { get; } = [];
    public IReadOnlyList<Choice<byte?>> Modules { get; } = [new(null, "Any module"), new(1, "Procedural"), new(2, "OOP"), new(3, "Event-driven")];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasRubric), nameof(CanEditRubric))] public partial RubricSummary? SelectedRubric { get; set; }
    [ObservableProperty] public partial string RubricName { get; set; } = "";
    [ObservableProperty] public partial Choice<byte?>? RubricModule { get; set; }
    [ObservableProperty] public partial string RubricTotal { get; set; } = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanEditRubric))] public partial bool IsNewRubric { get; set; }

    public bool HasRubric => SelectedRubric is not null || IsNewRubric;
    public bool CanEditRubric => IsNewRubric || SelectedRubric?.IsMine == true;

    private async Task LoadRubricsAsync(int? select = null)
    {
        var list = await host.RunAsync<RubricService, IReadOnlyList<RubricSummary>>(r => r.ListAsync(teacher.TeacherId));
        var keep = select ?? SelectedRubric?.RubricId;
        Rubrics.Clear();
        foreach (var r in list) Rubrics.Add(r);
        SelectedRubric = Rubrics.FirstOrDefault(r => r.RubricId == keep) ?? Rubrics.FirstOrDefault();
    }

    partial void OnSelectedRubricChanged(RubricSummary? value)
    {
        if (value is null) return;
        IsNewRubric = false;
        ShowRubric(value.Name, value.Module, value.Criteria);
    }

    private void ShowRubric(string name, byte? module, IReadOnlyList<RubricCriterionDraft> criteria)
    {
        RubricName = name;
        RubricModule = Modules.First(m => m.Value == module);
        Criteria.Clear();
        foreach (var c in criteria) Criteria.Add(new CriterionRow(c));
        UpdateTotal();
    }

    private void UpdateTotal() =>
        RubricTotal = $"{Criteria.Sum(c => int.TryParse(c.MaxPoints, out var p) ? p : 0)} points";

    [RelayCommand]
    private void NewRubric()
    {
        SelectedRubric = null;
        IsNewRubric = true;
        ShowRubric("My rubric", null, [new("Readability and naming", "Meaningful identifiers; the language's naming conventions; consistent indentation.", 6)]);
    }

    [RelayCommand]
    private async Task CopyRubricAsync()
    {
        if (SelectedRubric is not { } source) return;
        var id = 0;
        if (await RunAsync(async () => id = await host.RunAsync<RubricService, int>(r => r.CopyAsync(teacher.TeacherId, source.RubricId))))
        {
            await LoadRubricsAsync(id);
            Notice = $"Copied \"{source.Name}\". Edit your copy and save.";
        }
    }

    [RelayCommand]
    private void AddCriterion()
    {
        Criteria.Add(new CriterionRow(new RubricCriterionDraft("New criterion", "What the AI should look for.", 5)));
        UpdateTotal();
    }

    [RelayCommand]
    private void RemoveCriterion(CriterionRow? row)
    {
        if (row is not null) Criteria.Remove(row);
        UpdateTotal();
    }

    [RelayCommand]
    private async Task SaveRubricAsync()
    {
        var criteria = new List<RubricCriterionDraft>();
        foreach (var c in Criteria)
        {
            if (!int.TryParse(c.MaxPoints, out var points))
            {
                Error = $"Points for \"{c.Name}\" must be a whole number.";
                return;
            }
            criteria.Add(new RubricCriterionDraft(c.Name, c.Description, points));
        }
        var draft = new RubricDraft(IsNewRubric ? null : SelectedRubric?.RubricId, RubricName, RubricModule?.Value, criteria);
        var id = 0;
        if (await RunAsync(async () => id = await host.RunAsync<RubricService, int>(r => r.SaveAsync(teacher.TeacherId, draft))))
        {
            await LoadRubricsAsync(id);
            Notice = $"Rubric \"{RubricName}\" saved. Choose it for a problem under Activities.";
        }
    }

    [RelayCommand]
    private async Task DeleteRubricAsync()
    {
        if (SelectedRubric is not { IsMine: true } rubric) return;
        if (await RunAsync(() => host.RunAsync<RubricService>(r => r.DeleteAsync(teacher.TeacherId, rubric.RubricId))))
        {
            SelectedRubric = null;
            await LoadRubricsAsync();
            Notice = $"Rubric \"{rubric.Name}\" deleted.";
        }
    }

    // ── Usage (FR-T-36) ────────────────────────────────────────────────────────────────

    [ObservableProperty] public partial string UsageText { get; set; } = "";
    [ObservableProperty] public partial string? UsageProblem { get; set; }

    [RelayCommand]
    private async Task LoadUsageAsync()
    {
        var u = await host.RunAsync<EvaluationService, AiUsage>(e => e.UsageAsync(teacher.TeacherId));
        UsageText =
            $"{u.Completed} evaluated ({u.Local} by the free local AI, {u.Cloud} by the cloud AI)" +
            (u.AverageSeconds is { } s ? (s < 1 ? " · under a second each" : $" · about {s:0} s each") : "") +
            $" · {u.Queued} waiting · {u.Deferred} waiting for an AI · {u.NeedsReview} need you · {u.Failed} failed" +
            (u.Cloud > 0 ? $" · cloud tokens {u.CloudInputTokens:N0} in / {u.CloudOutputTokens:N0} out" : "");
        UsageProblem = u.LastProblem is { Length: > 0 } p && (u.Deferred + u.NeedsReview + u.Failed) > 0 ? $"Latest problem: {p}" : null;
    }
}
