using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>An activity in HASA Console's list.</summary>
public sealed record ActivitySummary(int ActivityId, string Title, int? DurationMinutes, int ProblemCount, decimal TotalPoints,
    DateTime CreatedAt, int SessionCount);

/// <param name="Languages">Allowed languages; empty = every language the problem offers.</param>
/// <param name="RubricId">FR-T-28: the rubric HASA Mentor evaluates it with; null = the module's default rubric.</param>
public sealed record ActivityProblemDraft(int ProblemId, decimal Points, IReadOnlyList<LanguageId> Languages, int? RubricId = null);

/// <summary>An activity as edited in the builder (FR-T-07). <see cref="ActivityId"/> null = new.</summary>
public sealed record ActivityDraft(
    int? ActivityId,
    string Title,
    int? DurationMinutes,
    bool AllowExternalPaste,
    bool AllowAutoComplete,
    ShieldTrigger ShieldTrigger,
    IReadOnlyList<ActivityProblemDraft> Problems)
{
    /// <summary>True when the activity has been used in a session: its problems and points can't change any more.</summary>
    public bool ProblemsLocked { get; init; }
}

/// <summary>
/// Activities (problem sets) built in HASA Console (FR-T-07). Once an activity has been used in a session its problem
/// list and points are fixed, so earlier gradebooks keep meaning the same thing; title, time limit and policies can
/// still change.
/// </summary>
public sealed class ActivityService(HasaLabDbContext db, TimeProvider clock)
{
    public const int MaxTitleLength = 200;
    public const int MaxProblems = 30;
    public const decimal MaxPoints = 1000m;
    public const int MaxDurationMinutes = 600;

    public Task<List<ActivitySummary>> ListAsync(int teacherId, CancellationToken ct = default) =>
        db.Activities.Where(a => a.TeacherId == teacherId)
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.ActivityId)
            .Select(a => new ActivitySummary(a.ActivityId, a.Title, a.DurationMinutes, a.Problems.Count,
                a.Problems.Sum(p => (decimal?)p.Points) ?? 0m, a.CreatedAt,
                db.LabSessions.Count(s => s.ActivityId == a.ActivityId)))
            .ToListAsync(ct);

    public async Task<ActivityDraft> GetAsync(int teacherId, int activityId, CancellationToken ct = default)
    {
        var activity = await db.Activities.AsNoTracking().Include(a => a.Problems)
                           .SingleOrDefaultAsync(a => a.ActivityId == activityId && a.TeacherId == teacherId, ct)
                       ?? throw NotFound();
        var used = await db.LabSessions.AnyAsync(s => s.ActivityId == activityId, ct);
        return new ActivityDraft(activity.ActivityId, activity.Title, activity.DurationMinutes, activity.AllowExternalPaste,
            activity.AllowAutoComplete, activity.ShieldTrigger,
            activity.Problems.OrderBy(p => p.SortOrder).Select(p => new ActivityProblemDraft(p.ProblemId, p.Points, LanguagesOf(p.AllowedLanguagesMask), p.RubricId)).ToList())
        {
            ProblemsLocked = used,
        };
    }

    /// <summary>Creates or updates the activity and returns its id. Throws <see cref="AccountException"/> with a message for the teacher.</summary>
    public async Task<int> SaveAsync(int teacherId, ActivityDraft draft, CancellationToken ct = default)
    {
        var title = (draft.Title ?? "").Trim();
        if (title.Length == 0) throw Invalid("Give the activity a title.");
        if (title.Length > MaxTitleLength) throw Invalid($"The title can be at most {MaxTitleLength} characters.");
        if (draft.DurationMinutes is { } minutes && (minutes < 1 || minutes > MaxDurationMinutes))
            throw Invalid($"The time limit must be between 1 and {MaxDurationMinutes} minutes, or empty for no limit.");

        Activity activity;
        var locked = false;
        if (draft.ActivityId is { } id)
        {
            activity = await db.Activities.Include(a => a.Problems).SingleOrDefaultAsync(a => a.ActivityId == id && a.TeacherId == teacherId, ct)
                       ?? throw NotFound();
            locked = await db.LabSessions.AnyAsync(s => s.ActivityId == id, ct);
        }
        else
        {
            activity = new Activity { TeacherId = teacherId, CreatedAt = clock.GetUtcNow().UtcDateTime };
            db.Activities.Add(activity);
        }

        activity.Title = title;
        activity.DurationMinutes = draft.DurationMinutes;
        activity.AllowExternalPaste = draft.AllowExternalPaste;
        activity.AllowAutoComplete = draft.AllowAutoComplete;
        activity.ShieldTrigger = draft.ShieldTrigger;

        await CheckRubricsAsync(teacherId, draft.Problems, ct);
        if (locked)
        {
            if (!SameProblems(activity.Problems, draft.Problems))
                throw Invalid("This activity was already used in a session, so its problems and points can't change. Duplicate it to make a changed copy.");
            // The rubric isn't part of the gradebook, so it can still change (later evaluations use the new one).
            foreach (var (row, d) in activity.Problems.OrderBy(p => p.SortOrder).Zip(draft.Problems)) row.RubricId = d.RubricId;
        }
        else
        {
            await ReplaceProblemsAsync(activity, draft.Problems, ct);
        }

        await db.SaveChangesAsync(ct);
        return activity.ActivityId;
    }

    /// <summary>A copy titled "… (copy)" with the same problems and policies, free to edit.</summary>
    public async Task<int> DuplicateAsync(int teacherId, int activityId, CancellationToken ct = default)
    {
        var draft = await GetAsync(teacherId, activityId, ct);
        var title = draft.Title.Length + 7 <= MaxTitleLength ? draft.Title + " (copy)" : draft.Title;
        return await SaveAsync(teacherId, draft with { ActivityId = null, Title = title }, ct);
    }

    /// <summary>Deletes an activity that has never been used in a session.</summary>
    public async Task DeleteAsync(int teacherId, int activityId, CancellationToken ct = default)
    {
        var activity = await db.Activities.Include(a => a.Problems).SingleOrDefaultAsync(a => a.ActivityId == activityId && a.TeacherId == teacherId, ct)
                       ?? throw NotFound();
        if (await db.LabSessions.AnyAsync(s => s.ActivityId == activityId, ct))
            throw Invalid("This activity was used in a session, so it's kept for the gradebook.");
        db.ActivityProblems.RemoveRange(activity.Problems);
        db.Activities.Remove(activity);
        await db.SaveChangesAsync(ct);
    }

    private async Task ReplaceProblemsAsync(Activity activity, IReadOnlyList<ActivityProblemDraft> problems, CancellationToken ct)
    {
        if (problems.Count == 0) throw Invalid("Add at least one problem.");
        if (problems.Count > MaxProblems) throw Invalid($"An activity can have at most {MaxProblems} problems.");
        if (problems.Select(p => p.ProblemId).Distinct().Count() != problems.Count) throw Invalid("A problem is in the list twice.");

        var ids = problems.Select(p => p.ProblemId).ToList();
        var known = await db.Problems.Where(p => ids.Contains(p.ProblemId))
            .Select(p => new { p.ProblemId, p.Title, p.ProblemType, p.IsPublished, Languages = p.Languages.Select(l => l.LanguageId).ToList() })
            .ToDictionaryAsync(p => p.ProblemId, ct);

        db.ActivityProblems.RemoveRange(activity.Problems);
        activity.Problems.Clear();
        var order = 0;
        foreach (var draft in problems)
        {
            if (!known.TryGetValue(draft.ProblemId, out var problem)) throw Invalid("One of the problems no longer exists in the problem bank.");
            if (!problem.IsPublished)
                throw Invalid($"\"{problem.Title}\" is a draft. Validate and publish it under Problems first, or remove it from the activity.");
            if (draft.Points <= 0 || draft.Points > MaxPoints) throw Invalid($"Points for \"{problem.Title}\" must be more than 0 and at most {MaxPoints:0}.");
            var notOffered = draft.Languages.Where(l => !problem.Languages.Contains(l)).ToList();
            if (notOffered.Count > 0)
                throw Invalid($"\"{problem.Title}\" isn't available in {string.Join(", ", notOffered.Select(l => LanguageInfo.Get(l).Name))}.");

            activity.Problems.Add(new ActivityProblem
            {
                ProblemId = draft.ProblemId,
                Points = decimal.Round(draft.Points, 2),
                SortOrder = ++order,
                RubricId = draft.RubricId,
                // Every offered language allowed = mask 0 (the default: new languages added to the problem later are allowed too).
                AllowedLanguagesMask = draft.Languages.Count == 0 || draft.Languages.Distinct().Count() == problem.Languages.Count
                    ? (byte)0
                    : ActivityProblem.MaskOf([.. draft.Languages]),
            });
        }
    }

    /// <summary>Only built-in rubrics and the teacher's own can be chosen.</summary>
    private async Task CheckRubricsAsync(int teacherId, IReadOnlyList<ActivityProblemDraft> problems, CancellationToken ct)
    {
        var ids = problems.Where(p => p.RubricId is not null).Select(p => p.RubricId!.Value).Distinct().ToList();
        if (ids.Count == 0) return;
        var usable = await db.Rubrics.CountAsync(r => ids.Contains(r.RubricId) && (r.IsDefault || r.CreatedBy == teacherId), ct);
        if (usable != ids.Count) throw Invalid("One of the chosen rubrics isn't available. Pick another under AI › Rubrics.");
    }

    /// <summary>The draft has the same problems, order, points and languages as the saved activity.</summary>
    private static bool SameProblems(List<ActivityProblem> current, IReadOnlyList<ActivityProblemDraft> draft)
    {
        var ordered = current.OrderBy(p => p.SortOrder).ToList();
        return ordered.Count == draft.Count
               && ordered.Zip(draft).All(x => x.First.ProblemId == x.Second.ProblemId
                                              && x.First.Points == decimal.Round(x.Second.Points, 2)
                                              && x.First.AllowedLanguagesMask == (x.Second.Languages.Count == 0 ? 0 : ActivityProblem.MaskOf([.. x.Second.Languages])));
    }

    private static List<LanguageId> LanguagesOf(byte mask) =>
        mask == 0 ? [] : LanguageInfo.All.Where(l => (mask & l.MaskBit) != 0).Select(l => l.Id).ToList();

    private static AccountException NotFound() => new(ErrorCodes.NotFound, "That activity was not found.", 404);
    private static AccountException Invalid(string message) => new(ErrorCodes.InvalidRequest, message);
}
