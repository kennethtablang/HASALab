using System.Text.Json;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Sessions;
using HasaLab.Judge.Assembly;
using HasaLab.Mentor;
using HasaLab.Protocol;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

public enum ReviewState : byte { NotStarted, Draft, Approved, Returned }

/// <summary>One student's final submission for one problem in the review queue (FR-T-31).</summary>
public sealed record ReviewRow(long SubmissionId, int SessionStudentId, string StudentName, int ProblemId, string ProblemCode, ProblemType ProblemType,
    Verdict Verdict, decimal Score, decimal Points, AiEvaluationStatus? AiStatus, ReviewState State, decimal? FinalScore, bool StudentViewed,
    int OpenClarifications);

/// <param name="Reviewed">Approved or returned.</param>
public sealed record ReviewQueue(bool SessionEnded, int Total, int Reviewed, int Returned, int WaitingForAi, IReadOnlyList<ReviewRow> Rows);

public sealed record ReviewCriterion(int CriterionId, string Name, string Description, int Max, decimal? AiScore, decimal? Score, string? Justification);

public sealed record ReviewImprovement(string Title, string Explanation, int? Line, string? Example);

public sealed record ReviewLineComment(int StartLine, int EndLine, LineCommentSeverity Severity, string Comment, bool ByTeacher);

public sealed record ReviewScore(int CriterionId, decimal? Score, string? Justification);

public sealed record ClarificationItem(int ClarificationId, long SubmissionId, int LabSessionId, string StudentName, string ActivityTitle, string ProblemTitle,
    string Message, DateTime CreatedAt, string? Reply, DateTime? RepliedAt);

/// <summary>
/// What the teacher works on (FR-T-31): the code, the tests, and the feedback, starting from HASA Mentor's draft when
/// there is one, otherwise from the rubric with no scores (grading without AI, FR-T-33).
/// </summary>
/// <param name="GradeQuality">Code quality counts in the score; off means the tests decide it alone.</param>
/// <param name="QualityCapped">No test passed and the AI settings say quality points need one: quality counts 0.</param>
/// <param name="ReplacedByNewAi">A newer AI evaluation replaced the edits saved earlier (after Regenerate).</param>
public sealed record ReviewDetail(ReviewRow Row, string ProblemTitle, LanguageId Language, string Code, int PassedTests, int TotalTests, string? CompileOutput,
    long? AiEvaluationId, string? AiModel, decimal CorrectnessWeight, bool GradeQuality, bool QualityCapped, bool ReplacedByNewAi,
    IReadOnlyList<ReviewCriterion> Criteria, string? Summary, IReadOnlyList<string> Strengths, IReadOnlyList<ReviewImprovement> Improvements,
    IReadOnlyList<ReviewLineComment> LineComments, string? TeacherComment, IReadOnlyList<ClarificationItem> Clarifications)
{
    /// <summary>The score this review gives now, from <see cref="Criteria"/>.</summary>
    public ReviewScoring Scoring => ReviewScoring.Of(Row.Score, Row.Points, CorrectnessWeight,
        GradeQuality ? (QualityCapped ? 0 : Criteria.Sum(c => c.Score ?? 0)) : null, GradeQuality ? Criteria.Sum(c => c.Max) : null);
}

/// <summary>The teacher's version, saved as a draft or approved.</summary>
public sealed record ReviewDraft(long SubmissionId, bool GradeQuality, IReadOnlyList<ReviewScore> Scores, string? Summary, IReadOnlyList<string> Strengths,
    IReadOnlyList<ReviewImprovement> Improvements, IReadOnlyList<ReviewLineComment> LineComments, string? TeacherComment);

/// <param name="Returned">Items returned now.</param>
/// <param name="WaitingForAi">Skipped: HASA Mentor hasn't evaluated them yet (open one to grade it without AI).</param>
/// <param name="NotApproved">Skipped: a draft the teacher hasn't approved.</param>
public sealed record ReturnResult(int Returned, int WaitingForAi, int NotApproved);

/// <summary>§13.7.2: correctness × weight + quality × (1 − weight), of the problem's points; the tests alone without quality.</summary>
public sealed record ReviewScoring(decimal Correctness, decimal CorrectnessMax, decimal? Quality, decimal? QualityMax, decimal Final, decimal Max)
{
    public static ReviewScoring Of(decimal score, decimal points, decimal weight, decimal? qualityPoints, decimal? rubricMax)
    {
        if (qualityPoints is null || rubricMax is not > 0) return new(R(score), R(points), null, null, R(score), R(points));
        var cMax = points * weight;
        var c = points == 0 ? 0 : score / points * cMax;
        var qMax = points - cMax;
        var q = Math.Clamp(qualityPoints.Value, 0, rubricMax.Value) / rubricMax.Value * qMax;
        return new(R(c), R(cMax), R(q), R(qMax), R(c) + R(q), R(points));
    }

    private static decimal R(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Review and Return Work (§13.8, FR-T-31–35, FR-S-18–20). The teacher's final version is stored in
/// <see cref="SubmissionReview"/>; HASA Mentor's original evaluation stays untouched beside it (audit, FR-T-34).
/// Returned work is read-only and is the only work a student can see in My Work.
/// </summary>
public sealed class ReviewService(HasaLabDbContext db, IHubContext<LabHub, ILabHubClient> hub, ConnectionRegistry connections, LabEvents events,
    TimeProvider clock)
{
    public const int MaxSummary = 2000;
    public const int MaxTeacherComment = 2000;
    public const int MaxListItems = 12;
    public const int MaxLineComments = 60;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ── The queue (FR-T-31) ──────────────────────────────────────────────────────────────

    public async Task<ReviewQueue> QueueAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        var session = await OwnSessionAsync(teacherId, labSessionId, ct);
        var rows = await RowsAsync(labSessionId, ct);
        return new ReviewQueue(session.Status == LabSessionStatus.Ended, rows.Count,
            rows.Count(r => r.State is ReviewState.Approved or ReviewState.Returned), rows.Count(r => r.State == ReviewState.Returned),
            rows.Count(r => r.State == ReviewState.NotStarted && IsBusy(r.AiStatus)), rows);
    }

    private static bool IsBusy(AiEvaluationStatus? s) => s is AiEvaluationStatus.Queued or AiEvaluationStatus.Running or AiEvaluationStatus.Deferred;

    /// <summary>Each student's final submission per problem (best score, latest among equals), as in HASA Mentor's queue.</summary>
    private async Task<List<ReviewRow>> RowsAsync(int labSessionId, CancellationToken ct)
    {
        var subs = await db.Submissions
            .Where(s => s.SessionStudent.LabSessionId == labSessionId && s.Verdict != Verdict.Pending && s.Verdict != Verdict.SystemError)
            .Select(s => new
            {
                s.SubmissionId, s.SessionStudentId, s.ProblemId, s.Score, s.Verdict, s.Problem.ExternalKey, s.Problem.ProblemType,
                Name = s.SessionStudent.Student.LastName + ", " + s.SessionStudent.Student.FirstName,
            })
            .ToListAsync(ct);
        var finals = subs.GroupBy(s => (s.SessionStudentId, s.ProblemId))
            .Select(g => g.OrderByDescending(s => s.Score).ThenByDescending(s => s.SubmissionId).First()).ToList();
        var ids = finals.Select(f => f.SubmissionId).ToList();
        var points = await db.LabSessions.Where(s => s.LabSessionId == labSessionId).SelectMany(s => s.Activity.Problems)
            .ToDictionaryAsync(p => p.ProblemId, p => p.Points, ct);
        var evals = (await db.AiEvaluations.Where(e => ids.Contains(e.SubmissionId)).Select(e => new { e.AiEvaluationId, e.SubmissionId, e.Status }).ToListAsync(ct))
            .GroupBy(e => e.SubmissionId).ToDictionary(g => g.Key, g => g.OrderByDescending(e => e.AiEvaluationId).First().Status);
        var reviews = await db.SubmissionReviews.Where(r => ids.Contains(r.SubmissionId))
            .ToDictionaryAsync(r => r.SubmissionId, r => new { r.Status, r.FinalScore, r.StudentViewedAt }, ct);
        var open = await db.ClarificationRequests.Where(c => ids.Contains(c.SubmissionId) && c.RepliedAt == null)
            .GroupBy(c => c.SubmissionId).ToDictionaryAsync(g => g.Key, g => g.Count(), ct);
        return finals.Select(f =>
            {
                var review = reviews.GetValueOrDefault(f.SubmissionId);
                var state = review is null ? ReviewState.NotStarted : review.Status switch
                {
                    ReviewStatus.Returned => ReviewState.Returned,
                    ReviewStatus.Approved => ReviewState.Approved,
                    _ => ReviewState.Draft,
                };
                return new ReviewRow(f.SubmissionId, f.SessionStudentId, f.Name, f.ProblemId, ProblemCatalog.CodeOf(f.ExternalKey, f.ProblemId), f.ProblemType,
                    f.Verdict, f.Score, points.GetValueOrDefault(f.ProblemId), evals.TryGetValue(f.SubmissionId, out var s) ? s : null, state,
                    review?.FinalScore, review?.StudentViewedAt is not null, open.GetValueOrDefault(f.SubmissionId));
            })
            .OrderBy(r => r.StudentName).ThenBy(r => r.ProblemCode).ToList();
    }

    // ── One review ───────────────────────────────────────────────────────────────────────

    private sealed record Basis(ReviewDetail Detail, int LabSessionId, LabSessionStatus SessionStatus, int RubricId, decimal? AiQualityPoints,
        SubmissionReview? Existing, int LineCount);

    public async Task<ReviewDetail> OpenAsync(int teacherId, long submissionId, CancellationToken ct = default) =>
        (await BasisAsync(teacherId, submissionId, ct)).Detail;

    private async Task<Basis> BasisAsync(int teacherId, long submissionId, CancellationToken ct)
    {
        var sub = await db.Submissions.Where(s => s.SubmissionId == submissionId && s.SessionStudent.LabSession.Activity.TeacherId == teacherId)
            .Select(s => new
            {
                s.SubmissionId, s.SessionStudentId, s.ProblemId, s.LanguageId, s.SourceCode, s.Verdict, s.Score, s.CompileOutput,
                s.SessionStudent.LabSessionId, s.SessionStudent.LabSession.ActivityId, SessionStatus = s.SessionStudent.LabSession.Status,
                s.Problem.Title, s.Problem.ExternalKey, s.Problem.ProblemType,
                Name = s.SessionStudent.Student.LastName + ", " + s.SessionStudent.Student.FirstName,
                Passed = s.Results.Count(r => r.Verdict == Verdict.Accepted), Total = s.Results.Count(),
            })
            .SingleOrDefaultAsync(ct) ?? throw new AccountException(ErrorCodes.NotFound, "That submission was not found.", 404);
        var points = await db.ActivityProblems.Where(ap => ap.ActivityId == sub.ActivityId && ap.ProblemId == sub.ProblemId).Select(ap => ap.Points).SingleAsync(ct);
        var code = await CodeAsync(sub.ProblemId, sub.LanguageId, sub.ProblemType, sub.SourceCode, ct);
        var settings = await AiSettings.LoadAsync(db, ct);
        var existing = await db.SubmissionReviews.SingleOrDefaultAsync(r => r.SubmissionId == submissionId, ct);
        var eval = await db.AiEvaluations.Where(e => e.SubmissionId == submissionId && e.Status == AiEvaluationStatus.Drafted)
            .OrderByDescending(e => e.AiEvaluationId).AsSplitQuery()
            .Select(e => new
            {
                e.AiEvaluationId, e.RubricId, e.ModelId, e.QualityPoints, e.Summary, e.StrengthsJson, e.ImprovementsJson,
                Scores = e.Scores.Select(x => new { x.CriterionId, x.Score, x.Justification }).ToList(),
                Lines = e.LineComments.Where(l => !l.IsHidden).OrderBy(l => l.StartLine).Select(l => new { l.StartLine, l.EndLine, l.Severity, l.Comment }).ToList(),
            })
            .FirstOrDefaultAsync(ct);
        var aiStatus = await db.AiEvaluations.Where(e => e.SubmissionId == submissionId).OrderByDescending(e => e.AiEvaluationId)
            .Select(e => (AiEvaluationStatus?)e.Status).FirstOrDefaultAsync(ct);
        var passedAny = sub.Verdict == Verdict.Accepted || sub.Passed > 0;
        var capped = settings.QualityNeedsPassedTest && !passedAny;
        var clarifications = await ClarificationsAsync(c => c.SubmissionId == submissionId, ct);

        // Which version to show: the teacher's saved one, unless a newer AI evaluation has arrived since (and it isn't returned).
        var useSaved = existing is not null && (existing.Status == ReviewStatus.Returned || eval is null || existing.AiEvaluationId >= eval.AiEvaluationId);
        var rubricId = useSaved && existing!.RubricId is { } saved ? saved : eval?.RubricId ?? await RubricService.ResolveAsync(db, sub.ActivityId, sub.ProblemId, ct);
        var rubric = await db.RubricCriteria.Where(c => c.RubricId == rubricId).OrderBy(c => c.SortOrder).ToListAsync(ct);

        IReadOnlyList<ReviewCriterion> criteria;
        string? summary;
        IReadOnlyList<string> strengths;
        IReadOnlyList<ReviewImprovement> improvements;
        IReadOnlyList<ReviewLineComment> lines;
        bool gradeQuality;
        if (useSaved)
        {
            criteria = Read<List<ReviewCriterion>>(existing!.FinalCriteriaJson) ?? [.. rubric.Select(c => new ReviewCriterion(c.CriterionId, c.Name, c.Description, c.MaxPoints, null, null, null))];
            summary = existing.FinalSummary;
            strengths = Read<List<string>>(existing.FinalStrengthsJson) ?? [];
            improvements = Read<List<ReviewImprovement>>(existing.FinalImprovementsJson) ?? [];
            lines = Read<List<ReviewLineComment>>(existing.FinalLineCommentsJson) ?? [];
            gradeQuality = existing.FinalQualityScore is not null;
        }
        else if (eval is not null)
        {
            criteria = [.. rubric.Select(c =>
            {
                var s = eval.Scores.FirstOrDefault(x => x.CriterionId == c.CriterionId);
                return new ReviewCriterion(c.CriterionId, c.Name, c.Description, c.MaxPoints, s?.Score, s?.Score, s?.Justification);
            })];
            summary = eval.Summary;
            strengths = Read<List<string>>(eval.StrengthsJson) ?? [];
            improvements = [.. (Read<List<ImprovementItem>>(eval.ImprovementsJson) ?? []).Select(i => new ReviewImprovement(i.Title, i.Explanation, i.Line, i.ExampleSnippet))];
            lines = [.. eval.Lines.Select(l => new ReviewLineComment(l.StartLine, l.EndLine, l.Severity, l.Comment, false))];
            gradeQuality = true;
        }
        else
        {
            // FR-T-33: no AI draft. The rubric is there if the teacher wants to grade quality by hand.
            criteria = [.. rubric.Select(c => new ReviewCriterion(c.CriterionId, c.Name, c.Description, c.MaxPoints, null, null, null))];
            summary = null;
            strengths = [];
            improvements = [];
            lines = [];
            gradeQuality = false;
        }

        var state = existing is null ? ReviewState.NotStarted : existing.Status switch
        {
            ReviewStatus.Returned => ReviewState.Returned,
            ReviewStatus.Approved => ReviewState.Approved,
            _ => ReviewState.Draft,
        };
        var row = new ReviewRow(sub.SubmissionId, sub.SessionStudentId, sub.Name, sub.ProblemId, ProblemCatalog.CodeOf(sub.ExternalKey, sub.ProblemId), sub.ProblemType,
            sub.Verdict, sub.Score, points, aiStatus, state, existing?.FinalScore, existing?.StudentViewedAt is not null, clarifications.Count(c => c.RepliedAt is null));
        var detail = new ReviewDetail(row, sub.Title, sub.LanguageId, code, sub.Passed, sub.Total, sub.CompileOutput,
            useSaved ? existing!.AiEvaluationId : eval?.AiEvaluationId, eval?.ModelId, existing?.CorrectnessWeight ?? settings.CorrectnessWeight,
            gradeQuality, capped, existing is not null && !useSaved, criteria, summary, strengths, improvements, lines, existing?.TeacherComment, clarifications);
        return new Basis(detail, sub.LabSessionId, sub.SessionStatus, rubricId, eval?.QualityPoints, existing, code.Replace("\r\n", "\n").Split('\n').Length);
    }

    /// <summary>The program as the student wrote it (fill-in answers filled into the template).</summary>
    private async Task<string> CodeAsync(int problemId, LanguageId language, ProblemType type, string source, CancellationToken ct)
    {
        if (type != ProblemType.FillBlanks) return source;
        var template = await db.ProblemLanguages.Where(l => l.ProblemId == problemId && l.LanguageId == language).Select(l => l.Template).SingleOrDefaultAsync(ct);
        return template is not null && SourceAssembler.ParseAnswers(source) is { } answers ? SourceAssembler.FillBlanks(template, answers) : source;
    }

    /// <summary>FR-T-31: saves the teacher's version as a draft, or approves it for returning.</summary>
    public async Task<ReviewScoring> SaveAsync(int teacherId, ReviewDraft draft, bool approve, CancellationToken ct = default)
    {
        var basis = await BasisAsync(teacherId, draft.SubmissionId, ct);
        var review = Apply(basis, draft, teacherId, approve);
        await db.SaveChangesAsync(ct);
        return ReviewScoring.Of(review.CorrectnessScore, review.MaxScore, review.CorrectnessWeight, review.FinalQualityScore, review.QualityMax);
    }

    private SubmissionReview Apply(Basis basis, ReviewDraft draft, int teacherId, bool approve)
    {
        if (basis.SessionStatus != LabSessionStatus.Ended)
            throw new AccountException(ErrorCodes.InvalidRequest, "End the session first: students can still submit until then.");
        if (basis.Existing?.Status == ReviewStatus.Returned)
            throw new AccountException(ErrorCodes.InvalidRequest, "This work was already returned to the student; returned work can't be changed.");
        var d = basis.Detail;

        var criteria = new List<ReviewCriterion>();
        foreach (var c in d.Criteria)
        {
            var given = draft.Scores.FirstOrDefault(s => s.CriterionId == c.CriterionId);
            if (draft.GradeQuality && given?.Score is not { } score)
                throw new AccountException(ErrorCodes.InvalidRequest, $"Give \"{c.Name}\" a score, or turn off grading code quality.");
            if (given?.Score is { } s && (s < 0 || s > c.Max || decimal.Round(s, 2) != s))
                throw new AccountException(ErrorCodes.InvalidRequest, $"\"{c.Name}\" takes a score from 0 to {c.Max}.");
            criteria.Add(c with { Score = given?.Score, Justification = Clip(given?.Justification, 1000) });
        }
        if (draft.Scores.Any(s => d.Criteria.All(c => c.CriterionId != s.CriterionId)))
            throw new AccountException(ErrorCodes.InvalidRequest, "A score doesn't belong to this problem's rubric.");
        if (draft.Summary?.Length > MaxSummary || draft.TeacherComment?.Length > MaxTeacherComment)
            throw new AccountException(ErrorCodes.InvalidRequest, $"The summary and your comment can be up to {MaxSummary} characters each.");
        if (draft.Strengths.Count > MaxListItems || draft.Improvements.Count > MaxListItems)
            throw new AccountException(ErrorCodes.InvalidRequest, $"Up to {MaxListItems} strengths and {MaxListItems} improvements.");
        if (draft.LineComments.Count > MaxLineComments)
            throw new AccountException(ErrorCodes.InvalidRequest, $"Up to {MaxLineComments} line comments.");

        var strengths = draft.Strengths.Select(s => Clip(s, 300)).OfType<string>().ToList();
        var improvements = draft.Improvements
            .Select(i => new ReviewImprovement(Clip(i.Title, 120) ?? "", Clip(i.Explanation, 1000) ?? "", i.Line is { } l ? Math.Clamp(l, 1, basis.LineCount) : null, Clip(i.Example, 500)))
            .Where(i => i.Title.Length > 0 || i.Explanation.Length > 0).ToList();
        var lines = new List<ReviewLineComment>();
        foreach (var l in draft.LineComments)
        {
            if (Clip(l.Comment, 500) is not { } text) continue;
            if (!Enum.IsDefined(l.Severity)) throw new AccountException(ErrorCodes.InvalidRequest, "Unknown line comment type.");
            if (l.StartLine < 1 || l.StartLine > basis.LineCount)
                throw new AccountException(ErrorCodes.InvalidRequest, $"Line comments must point at lines 1 to {basis.LineCount}.");
            lines.Add(l with { EndLine = Math.Clamp(l.EndLine, l.StartLine, basis.LineCount), Comment = text });
        }

        var review = basis.Existing;
        if (review is null)
        {
            review = new SubmissionReview { SubmissionId = draft.SubmissionId, CorrectnessWeight = d.CorrectnessWeight };
            db.SubmissionReviews.Add(review);
        }
        var rubricMax = d.Criteria.Sum(c => c.Max);
        review.ReviewedBy = teacherId;
        review.AiEvaluationId = d.AiEvaluationId;
        review.RubricId = basis.RubricId;
        review.AiQualityScore = basis.AiQualityPoints;   // the AI's proposal, kept for the audit
        review.CorrectnessScore = d.Row.Score;
        review.MaxScore = d.Row.Points;
        review.QualityMax = draft.GradeQuality ? rubricMax : null;
        review.FinalQualityScore = draft.GradeQuality ? (d.QualityCapped ? 0 : criteria.Sum(c => c.Score ?? 0)) : null;
        review.FinalScore = ReviewScoring.Of(d.Row.Score, d.Row.Points, review.CorrectnessWeight, review.FinalQualityScore, review.QualityMax).Final;
        review.FinalSummary = Clip(draft.Summary, MaxSummary);
        review.FinalCriteriaJson = JsonSerializer.Serialize(criteria, Json);
        review.FinalStrengthsJson = JsonSerializer.Serialize(strengths, Json);
        review.FinalImprovementsJson = JsonSerializer.Serialize(improvements, Json);
        review.FinalLineCommentsJson = JsonSerializer.Serialize(lines, Json);
        review.TeacherComment = Clip(draft.TeacherComment, MaxTeacherComment);
        review.Status = approve ? ReviewStatus.Approved : ReviewStatus.Draft;
        review.UpdatedAt = Now;
        return review;
    }

    private static ReviewDraft DraftOf(ReviewDetail d) => new(d.Row.SubmissionId, d.GradeQuality,
        [.. d.Criteria.Select(c => new ReviewScore(c.CriterionId, c.Score, c.Justification))], d.Summary, d.Strengths, d.Improvements, d.LineComments, d.TeacherComment);

    // ── Return Work (FR-T-32) ────────────────────────────────────────────────────────────

    /// <summary>
    /// Ending a session makes connected students' PCs send their last code (FR-T-17), accepted for
    /// <see cref="SubmissionLimits.FinalSubmitGrace"/>. Until those are in and judged, a student's final submission may
    /// still change, so nothing is returned yet.
    /// </summary>
    private async Task RefuseWhileFinalsArriveAsync(int id, CancellationToken ct)
    {
        if (await db.Submissions.AnyAsync(s => s.SessionStudent.LabSessionId == id && s.Verdict == Verdict.Pending, ct))
            throw new AccountException(ErrorCodes.InvalidRequest, "Some submissions are still being judged. Try again in a moment.");
        var endedAt = await db.LabSessions.Where(s => s.LabSessionId == id).Select(s => s.EndedAt).SingleAsync(ct);
        var arriving = endedAt is { } ended && Now - ended < SubmissionLimits.FinalSubmitGrace
                       && connections.All.Any(c => c.LabSessionId == id);
        if (arriving)
            throw new AccountException(ErrorCodes.InvalidRequest,
                "Students' PCs are still sending their last code (up to 2 minutes after the session ends). Try again in a moment.");
    }

    /// <summary>
    /// Returns approved work to the students: the given submissions, or the whole session. With
    /// <paramref name="approveAll"/> ("Approve all and return") unreviewed work is approved as it stands first: HASA
    /// Mentor's draft, or the test score alone when there is no AI draft; work the AI is still evaluating is skipped.
    /// </summary>
    public async Task<ReturnResult> ReturnAsync(int teacherId, int labSessionId, IReadOnlyCollection<long>? submissionIds, bool approveAll,
        CancellationToken ct = default)
    {
        var session = await OwnSessionAsync(teacherId, labSessionId, ct);
        if (session.Status != LabSessionStatus.Ended)
            throw new AccountException(ErrorCodes.InvalidRequest, "End the session first: students can still submit until then.");
        await RefuseWhileFinalsArriveAsync(labSessionId, ct);
        var rows = (await RowsAsync(labSessionId, ct)).Where(r => submissionIds is null || submissionIds.Contains(r.SubmissionId)).ToList();
        if (submissionIds is not null && rows.Count != submissionIds.Distinct().Count())
            throw new AccountException(ErrorCodes.NotFound, "Only each student's final submission per problem can be returned.", 404);

        int waiting = 0, notApproved = 0;
        var toReturn = new List<long>();
        foreach (var row in rows.Where(r => r.State != ReviewState.Returned))
        {
            if (row.State == ReviewState.Approved) { toReturn.Add(row.SubmissionId); continue; }
            if (!approveAll) { notApproved++; continue; }
            if (row.State == ReviewState.NotStarted && IsBusy(row.AiStatus)) { waiting++; continue; }
            var basis = await BasisAsync(teacherId, row.SubmissionId, ct);
            Apply(basis, DraftOf(basis.Detail), teacherId, approve: true);
            toReturn.Add(row.SubmissionId);
        }
        await db.SaveChangesAsync(ct);
        if (toReturn.Count == 0) return new ReturnResult(0, waiting, notApproved);

        var now = Now;
        await db.SubmissionReviews.Where(r => toReturn.Contains(r.SubmissionId) && r.Status == ReviewStatus.Approved)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, ReviewStatus.Returned).SetProperty(r => r.ReturnedAt, now).SetProperty(r => r.UpdatedAt, now), ct);

        // Tell the students who are online (FR-S-18: "New feedback available").
        var perStudent = await db.Submissions.Where(s => toReturn.Contains(s.SubmissionId))
            .GroupBy(s => s.SessionStudent.Student.UserId).Select(g => new { UserId = g.Key, Count = g.Count() }).ToListAsync(ct);
        foreach (var student in perStudent)
            if (student.UserId is { } userId && connections.FindByUser(userId) is { } online)
                await hub.Clients.Client(online.ConnectionId).WorkReturned(new WorkReturnedNotice(labSessionId, session.Title, student.Count));
        events.RaiseWorkReturned(labSessionId);
        return new ReturnResult(toReturn.Count, waiting, notApproved);
    }

    // ── Clarifications (FR-S-20, FR-T-35) ────────────────────────────────────────────────

    public Task<List<ClarificationItem>> InboxAsync(int teacherId, CancellationToken ct = default) =>
        ClarificationsAsync(c => c.Submission.SessionStudent.LabSession.Activity.TeacherId == teacherId, ct, newestFirst: true);

    public Task<int> UnansweredAsync(int teacherId, CancellationToken ct = default) =>
        db.ClarificationRequests.CountAsync(c => c.RepliedAt == null && c.Submission.SessionStudent.LabSession.Activity.TeacherId == teacherId, ct);

    public async Task ReplyAsync(int teacherId, int clarificationId, string reply, CancellationToken ct = default)
    {
        var request = await db.ClarificationRequests.Include(c => c.Submission).ThenInclude(s => s.SessionStudent).ThenInclude(s => s.Student)
                          .SingleOrDefaultAsync(c => c.ClarificationRequestId == clarificationId && c.Submission.SessionStudent.LabSession.Activity.TeacherId == teacherId, ct)
                      ?? throw new AccountException(ErrorCodes.NotFound, "That request was not found.", 404);
        request.TeacherReply = Clip(reply, ClarificationLimits.MaxMessageChars)
                               ?? throw new AccountException(ErrorCodes.InvalidRequest, "Write a reply first.");
        request.RepliedAt = Now;
        request.ReplyViewedAt = null;
        await db.SaveChangesAsync(ct);
        if (request.Submission.SessionStudent.Student.UserId is { } userId && connections.FindByUser(userId) is { } online)
            await hub.Clients.Client(online.ConnectionId).ClarificationAnswered(request.SubmissionId);
    }

    private async Task<List<ClarificationItem>> ClarificationsAsync(System.Linq.Expressions.Expression<Func<ClarificationRequest, bool>> filter, CancellationToken ct,
        bool newestFirst = false)
    {
        var items = await db.ClarificationRequests.Where(filter)
            .Select(c => new ClarificationItem(c.ClarificationRequestId, c.SubmissionId, c.Submission.SessionStudent.LabSessionId,
                c.Submission.SessionStudent.Student.LastName + ", " + c.Submission.SessionStudent.Student.FirstName,
                c.Submission.SessionStudent.LabSession.Activity.Title, c.Submission.Problem.Title, c.StudentMessage, c.CreatedAt, c.TeacherReply, c.RepliedAt))
            .ToListAsync(ct);
        return newestFirst
            ? [.. items.OrderBy(c => c.RepliedAt is not null).ThenByDescending(c => c.CreatedAt)]   // unanswered first
            : [.. items.OrderBy(c => c.CreatedAt)];
    }

    // ── My Work (FR-S-18–20): only the signed-in student's returned work ────────────────

    public async Task<IReadOnlyList<MyWorkActivity>> MyWorkAsync(int userId, CancellationToken ct = default)
    {
        await NotInLiveSessionAsync(userId, ct);
        var items = await db.SubmissionReviews
            .Where(r => r.Status == ReviewStatus.Returned && r.Submission.SessionStudent.Student.UserId == userId)
            .Select(r => new
            {
                r.SubmissionId, r.Submission.ProblemId, r.Submission.Problem.Title, r.Submission.LanguageId, r.Submission.Verdict, r.FinalScore, r.MaxScore,
                r.ReturnedAt, r.StudentViewedAt,
                NewReply = db.ClarificationRequests.Any(c => c.SubmissionId == r.SubmissionId && c.RepliedAt != null && c.ReplyViewedAt == null),
                r.Submission.SessionStudent.LabSessionId, Activity = r.Submission.SessionStudent.LabSession.Activity.Title,
                Section = r.Submission.SessionStudent.LabSession.Section.Code, r.Submission.SessionStudent.LabSession.StartedAt,
            })
            .ToListAsync(ct);
        return items.GroupBy(i => i.LabSessionId)
            .Select(g => new MyWorkActivity(g.Key, g.First().Activity, g.First().Section, Utc(g.First().StartedAt ?? g.First().ReturnedAt!.Value),
                g.Sum(i => i.FinalScore), g.Sum(i => i.MaxScore),
                [.. g.OrderBy(i => i.Title).Select(i => new MyWorkProblem(i.SubmissionId, i.ProblemId, i.Title, i.LanguageId, i.Verdict, i.FinalScore, i.MaxScore,
                    Utc(i.ReturnedAt!.Value), i.StudentViewedAt is null, i.NewReply))]))
            .OrderByDescending(a => a.SessionDate).ToList();
    }

    public async Task<MyWorkDetail> MyWorkDetailAsync(int userId, long submissionId, CancellationToken ct = default)
    {
        await NotInLiveSessionAsync(userId, ct);
        var review = await OwnReturnedAsync(userId, submissionId, ct);
        var sub = await db.Submissions.Where(s => s.SubmissionId == submissionId)
            .Select(s => new { s.ProblemId, s.LanguageId, s.SourceCode, s.Problem.ProblemType, s.Problem.Title, Activity = s.SessionStudent.LabSession.Activity.Title })
            .SingleAsync(ct);
        var code = await CodeAsync(sub.ProblemId, sub.LanguageId, sub.ProblemType, sub.SourceCode, ct);
        var tests = await SubmissionService.LoadReportAsync(db, submissionId, liveResult: null, ct);
        var scoring = ReviewScoring.Of(review.CorrectnessScore, review.MaxScore, review.CorrectnessWeight, review.FinalQualityScore, review.QualityMax);
        var criteria = review.FinalQualityScore is null ? [] : Read<List<ReviewCriterion>>(review.FinalCriteriaJson) ?? [];
        var clarifications = await db.ClarificationRequests.Where(c => c.SubmissionId == submissionId).OrderBy(c => c.CreatedAt).ToListAsync(ct);

        // Opened: clears the "new" badge and any unread reply.
        var now = Now;
        review.StudentViewedAt ??= now;
        foreach (var c in clarifications.Where(c => c.RepliedAt is not null && c.ReplyViewedAt is null)) c.ReplyViewedAt = now;
        await db.SaveChangesAsync(ct);

        return new MyWorkDetail(submissionId, sub.Activity, sub.Title, sub.LanguageId, code,
            scoring.Correctness, scoring.CorrectnessMax, scoring.Quality, scoring.QualityMax, scoring.Final, scoring.Max,
            [.. criteria.Select(c => new MyWorkCriterion(c.Name, c.Score ?? 0, c.Max, c.Justification))],
            review.FinalSummary, Read<List<string>>(review.FinalStrengthsJson) ?? [],
            [.. (Read<List<ReviewImprovement>>(review.FinalImprovementsJson) ?? []).Select(i => new MyWorkImprovement(i.Title, i.Explanation, i.Line, i.Example))],
            [.. (Read<List<ReviewLineComment>>(review.FinalLineCommentsJson) ?? []).Select(l => new MyWorkLineComment(l.StartLine, l.EndLine, l.Severity, l.Comment, l.ByTeacher))],
            review.TeacherComment, review.AiEvaluationId is not null, tests,
            [.. clarifications.Select(c => new MyWorkClarification(c.ClarificationRequestId, c.StudentMessage, Utc(c.CreatedAt), c.TeacherReply, c.RepliedAt is { } r ? Utc(r) : null))],
            CanAsk(clarifications));
    }

    /// <summary>FR-S-20: one open question at a time, a few per problem.</summary>
    private static bool CanAsk(IReadOnlyCollection<ClarificationRequest> existing) =>
        existing.Count < ClarificationLimits.MaxPerSubmission && existing.All(c => c.RepliedAt is not null);

    public async Task<MyWorkClarification> ClarifyAsync(int userId, long submissionId, string message, CancellationToken ct = default)
    {
        await NotInLiveSessionAsync(userId, ct);
        await OwnReturnedAsync(userId, submissionId, ct);
        var text = Clip(message, int.MaxValue) ?? throw new AccountException(ErrorCodes.InvalidRequest, "Write your question first.");
        if (text.Length > ClarificationLimits.MaxMessageChars)
            throw new AccountException(ErrorCodes.InvalidRequest, $"Keep it under {ClarificationLimits.MaxMessageChars} characters.");
        var existing = await db.ClarificationRequests.Where(c => c.SubmissionId == submissionId).ToListAsync(ct);
        if (!CanAsk(existing))
            throw new AccountException(ErrorCodes.InvalidRequest, existing.Any(c => c.RepliedAt is null)
                ? "Your teacher hasn't answered your last question yet."
                : $"You can ask up to {ClarificationLimits.MaxPerSubmission} questions about one problem. Talk to your teacher in class.");
        var request = new ClarificationRequest { SubmissionId = submissionId, StudentMessage = text, CreatedAt = Now };
        db.ClarificationRequests.Add(request);
        await db.SaveChangesAsync(ct);
        var teacherId = await db.Submissions.Where(s => s.SubmissionId == submissionId).Select(s => s.SessionStudent.LabSession.Activity.TeacherId).SingleAsync(ct);
        events.RaiseClarificationRequested(teacherId);
        return new MyWorkClarification(request.ClarificationRequestId, text, Utc(request.CreatedAt), null, null);
    }

    /// <summary>
    /// §13.9: feedback is never available during a session. HASA Student hides My Work then, but the Hub enforces it too,
    /// so earlier feedback can't be fetched by calling the API directly from a seat in a live or paused session.
    /// </summary>
    private async Task NotInLiveSessionAsync(int userId, CancellationToken ct)
    {
        if (await db.SessionStudents.AnyAsync(s => s.Student.UserId == userId && !s.IsRemoved
                && (s.LabSession.Status == LabSessionStatus.Live || s.LabSession.Status == LabSessionStatus.Paused), ct))
            throw new AccountException(ErrorCodes.InvalidRequest, "My Work is closed while you're in a live session.", 403);
    }

    private async Task<SubmissionReview> OwnReturnedAsync(int userId, long submissionId, CancellationToken ct) =>
        await db.SubmissionReviews.SingleOrDefaultAsync(r => r.SubmissionId == submissionId && r.Status == ReviewStatus.Returned
                                                             && r.Submission.SessionStudent.Student.UserId == userId, ct)
        ?? throw new AccountException(ErrorCodes.NotFound, "That work was not found.", 404);   // same answer for "not yours" and "not returned"

    // ── Helpers ──────────────────────────────────────────────────────────────────────────

    private async Task<(LabSessionStatus Status, string Title)> OwnSessionAsync(int teacherId, int labSessionId, CancellationToken ct)
    {
        var s = await db.LabSessions.Where(s => s.LabSessionId == labSessionId && s.Activity.TeacherId == teacherId)
            .Select(s => new { s.Status, s.Activity.Title }).SingleOrDefaultAsync(ct)
            ?? throw new AccountException(ErrorCodes.SessionNotFound, "That session was not found.", 404);
        return (s.Status, s.Title);
    }

    private static T? Read<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json, Json); }
        catch (JsonException) { return null; }
    }

    private static string? Clip(string? text, int max)
    {
        var t = text?.Trim();
        return string.IsNullOrEmpty(t) ? null : t.Length <= max ? t : t[..max];
    }

    private static DateTimeOffset Utc(DateTime t) => new(DateTime.SpecifyKind(t, DateTimeKind.Utc));
}
