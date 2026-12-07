using System.Text.Json;
using HasaLab.Core.Entities;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Mentor;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>When HASA Mentor evaluates submissions (FR-T-30).</summary>
public enum EvaluationTrigger : byte { AfterSession = 0, OnAccepted = 1, Manual = 2 }

/// <summary>
/// FR-T-29 AI settings for the lab, kept in AppSetting <c>Mentor.Settings</c>. The defaults are the free-forever AI
/// (§13.7.3): local Ollama with Qwen2.5-Coder. No API key is ever stored here: the optional cloud AI uses the
/// Anthropic SDK's own credential store on the teacher PC.
/// </summary>
public sealed record AiSettings(
    MentorMode Mode = MentorMode.Local,
    string LocalEndpoint = MentorSettings.DefaultLocalEndpoint,
    string LocalModel = MentorSettings.DefaultLocalModel,
    string? CloudModel = null,
    string FeedbackLanguage = "English",
    EvaluationTrigger Trigger = EvaluationTrigger.AfterSession,
    decimal CorrectnessWeight = 0.70m,
    bool QualityNeedsPassedTest = true,
    bool AllowPracticeHints = true)
{
    public const string SettingKey = "Mentor.Settings";
    public static readonly string[] FeedbackLanguages = ["English", "Filipino", "Taglish"];

    public decimal QualityWeight => 1m - CorrectnessWeight;

    public MentorSettings ToMentorSettings() => new(Mode, CloudModel, LocalEndpoint, LocalModel, FeedbackLanguage);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public static async Task<AiSettings> LoadAsync(HasaLabDbContext db, CancellationToken ct = default)
    {
        var json = await db.AppSettings.Where(a => a.Key == SettingKey).Select(a => a.Value).SingleOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(json)) return new AiSettings();
        try
        {
            return JsonSerializer.Deserialize<AiSettings>(json, Json) ?? new AiSettings();
        }
        catch (JsonException)
        {
            return new AiSettings();
        }
    }

    /// <summary>Checks and saves the settings; returns what was saved.</summary>
    public static async Task<AiSettings> SaveAsync(HasaLabDbContext db, AiSettings settings, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(settings.LocalEndpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new AccountException(ErrorCodes.InvalidRequest, "The local AI address must look like http://ai-pc:11434.");
        if (string.IsNullOrWhiteSpace(settings.LocalModel) || settings.LocalModel.Length > 100)
            throw new AccountException(ErrorCodes.InvalidRequest, "Give the local model's name, e.g. qwen2.5-coder:7b.");
        if (!FeedbackLanguages.Contains(settings.FeedbackLanguage))
            throw new AccountException(ErrorCodes.InvalidRequest, "Feedback language must be English, Filipino or Taglish.");
        if (settings.CorrectnessWeight is < 0m or > 1m || decimal.Round(settings.CorrectnessWeight, 2) != settings.CorrectnessWeight)
            throw new AccountException(ErrorCodes.InvalidRequest, "The correctness weight must be a whole percentage from 0% to 100%.");   // reviews keep it as 0.70
        var clean = settings with { LocalEndpoint = settings.LocalEndpoint.Trim(), LocalModel = settings.LocalModel.Trim(), CloudModel = string.IsNullOrWhiteSpace(settings.CloudModel) ? null : settings.CloudModel.Trim() };
        var row = await db.AppSettings.SingleOrDefaultAsync(a => a.Key == SettingKey, ct);
        var json = JsonSerializer.Serialize(clean, Json);
        if (row is null) db.AppSettings.Add(new AppSetting { Key = SettingKey, Value = json });
        else row.Value = json;
        await db.SaveChangesAsync(ct);
        return clean;
    }
}

public sealed record RubricCriterionDraft(string Name, string Description, int MaxPoints);

/// <param name="RubricId">Null = new.</param>
public sealed record RubricDraft(int? RubricId, string Name, byte? Module, IReadOnlyList<RubricCriterionDraft> Criteria);

/// <param name="IsMine">The teacher's own rubric (editable); built-in defaults are read-only and can be copied.</param>
public sealed record RubricSummary(int RubricId, string Name, byte? Module, bool IsDefault, bool IsMine, int MaxPoints, IReadOnlyList<RubricCriterionDraft> Criteria);

/// <summary>
/// FR-T-28 Rubric Builder: the built-in default rubrics (§13.7.1, read-only) and each teacher's own, assigned per
/// activity problem. A problem without one uses its module's default, then the general default.
/// </summary>
public sealed class RubricService(HasaLabDbContext db)
{
    public const int MaxCriteria = 12;
    public const int MaxCriterionPoints = 20;

    public async Task<IReadOnlyList<RubricSummary>> ListAsync(int teacherId, CancellationToken ct = default)
    {
        var rubrics = await db.Rubrics.Include(r => r.Criteria)
            .Where(r => r.IsDefault || r.CreatedBy == teacherId)
            .OrderByDescending(r => r.IsDefault).ThenBy(r => r.Module).ThenBy(r => r.Name)
            .ToListAsync(ct);
        return [.. rubrics.Select(r => Summary(r, teacherId))];
    }

    public async Task<int> SaveAsync(int teacherId, RubricDraft draft, CancellationToken ct = default)
    {
        var name = (draft.Name ?? "").Trim();
        if (name.Length is 0 or > 100) throw new AccountException(ErrorCodes.InvalidRequest, "Give the rubric a name (up to 100 characters).");
        var criteria = (draft.Criteria ?? []).Select(c => c with { Name = (c.Name ?? "").Trim(), Description = (c.Description ?? "").Trim() }).ToList();
        if (criteria.Count is 0 or > MaxCriteria) throw new AccountException(ErrorCodes.InvalidRequest, $"A rubric needs 1 to {MaxCriteria} criteria.");
        foreach (var c in criteria)
        {
            if (c.Name.Length is 0 or > 100) throw new AccountException(ErrorCodes.InvalidRequest, "Every criterion needs a name (up to 100 characters).");
            if (c.Description.Length is 0 or > 1000) throw new AccountException(ErrorCodes.InvalidRequest, $"Describe what \"{c.Name}\" looks for (the AI scores against it).");
            if (c.MaxPoints is < 1 or > MaxCriterionPoints) throw new AccountException(ErrorCodes.InvalidRequest, $"\"{c.Name}\" must be worth 1 to {MaxCriterionPoints} points.");
        }
        if (criteria.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new AccountException(ErrorCodes.InvalidRequest, "Two criteria have the same name.");
        if (draft.Module is not (null or 1 or 2 or 3)) throw new AccountException(ErrorCodes.InvalidRequest, "Unknown module.");

        Rubric rubric;
        if (draft.RubricId is { } id)
        {
            rubric = await db.Rubrics.Include(r => r.Criteria).SingleOrDefaultAsync(r => r.RubricId == id, ct)
                     ?? throw new AccountException(ErrorCodes.NotFound, "That rubric was not found.", 404);
            if (rubric.IsDefault || rubric.CreatedBy != teacherId)
                throw new AccountException(ErrorCodes.InvalidRequest, "Built-in and other teachers' rubrics can't be changed. Copy it to make your own.");
            if (await db.AiEvaluations.AnyAsync(e => e.RubricId == id, ct)
                && !SameCriteria(rubric.Criteria.OrderBy(c => c.SortOrder).Select(c => new RubricCriterionDraft(c.Name, c.Description, c.MaxPoints)).ToList(), criteria))
                throw new AccountException(ErrorCodes.InvalidRequest, "Submissions were already evaluated with this rubric, so its criteria are fixed. Copy it to make a changed version.");
            db.RubricCriteria.RemoveRange(rubric.Criteria.Where(c => !criteria.Any(n => n.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase))));
        }
        else
        {
            rubric = new Rubric { CreatedBy = teacherId };
            db.Rubrics.Add(rubric);
        }
        rubric.Name = name;
        rubric.Module = draft.Module;
        for (var i = 0; i < criteria.Count; i++)
        {
            var c = criteria[i];
            var existing = rubric.Criteria.FirstOrDefault(x => x.Name.Equals(c.Name, StringComparison.OrdinalIgnoreCase));
            if (existing is null) rubric.Criteria.Add(existing = new RubricCriterion());
            existing.Name = c.Name;
            existing.Description = c.Description;
            existing.MaxPoints = c.MaxPoints;
            existing.SortOrder = i + 1;
        }
        await db.SaveChangesAsync(ct);
        return rubric.RubricId;
    }

    /// <summary>Copies any visible rubric (e.g. a default) into a new one of the teacher's own.</summary>
    public async Task<int> CopyAsync(int teacherId, int rubricId, CancellationToken ct = default)
    {
        var source = (await ListAsync(teacherId, ct)).SingleOrDefault(r => r.RubricId == rubricId)
                     ?? throw new AccountException(ErrorCodes.NotFound, "That rubric was not found.", 404);
        return await SaveAsync(teacherId, new RubricDraft(null, $"{source.Name} (copy)", source.Module, source.Criteria), ct);
    }

    public async Task DeleteAsync(int teacherId, int rubricId, CancellationToken ct = default)
    {
        var rubric = await db.Rubrics.Include(r => r.Criteria).SingleOrDefaultAsync(r => r.RubricId == rubricId && r.CreatedBy == teacherId && !r.IsDefault, ct)
                     ?? throw new AccountException(ErrorCodes.NotFound, "Only your own rubrics can be deleted.", 404);
        if (await db.ActivityProblems.AnyAsync(ap => ap.RubricId == rubricId, ct))
            throw new AccountException(ErrorCodes.InvalidRequest, "An activity uses this rubric. Choose another rubric there first.");
        if (await db.AiEvaluations.AnyAsync(e => e.RubricId == rubricId, ct) || await db.SubmissionReviews.AnyAsync(r => r.RubricId == rubricId, ct))
            throw new AccountException(ErrorCodes.InvalidRequest, "Submissions were evaluated or reviewed with this rubric, so it's kept for the record.");
        db.RubricCriteria.RemoveRange(rubric.Criteria);
        db.Rubrics.Remove(rubric);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The rubric a problem is evaluated with: the activity's choice, else the module default, else the general default.</summary>
    public static async Task<int> ResolveAsync(HasaLabDbContext db, int activityId, int problemId, CancellationToken ct = default)
    {
        var chosen = await db.ActivityProblems.Where(ap => ap.ActivityId == activityId && ap.ProblemId == problemId)
            .Select(ap => new { ap.RubricId, ap.Problem.Topic.Module }).SingleAsync(ct);
        if (chosen.RubricId is { } id) return id;
        return await db.Rubrics.Where(r => r.IsDefault && (r.Module == chosen.Module || r.Module == null))
            .OrderBy(r => r.Module == null ? 1 : 0).Select(r => r.RubricId).FirstAsync(ct);
    }

    private static RubricSummary Summary(Rubric r, int teacherId) =>
        new(r.RubricId, r.Name, r.Module, r.IsDefault, r.CreatedBy == teacherId && !r.IsDefault, r.Criteria.Sum(c => c.MaxPoints),
            [.. r.Criteria.OrderBy(c => c.SortOrder).Select(c => new RubricCriterionDraft(c.Name, c.Description, c.MaxPoints))]);

    private static bool SameCriteria(IReadOnlyList<RubricCriterionDraft> a, IReadOnlyList<RubricCriterionDraft> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.Name.Equals(p.Second.Name, StringComparison.OrdinalIgnoreCase) && p.First.MaxPoints == p.Second.MaxPoints);
}
