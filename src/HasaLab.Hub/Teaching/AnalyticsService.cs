using HasaLab.Core.Analysis;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Judge.Assembly;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>FR-T-21: how one problem went in a session.</summary>
/// <param name="AverageAttempts">Submissions per student who submitted at all.</param>
/// <param name="MedianMinutesToSolve">From the session start to each solver's first Accepted.</param>
public sealed record ProblemStats(
    int ProblemId, string Code, string Title,
    int Joined, int Attempted, int Solved,
    double SolveRate, double AverageAttempts,
    Verdict? MostCommonVerdict, IReadOnlyDictionary<Verdict, int> Verdicts,
    IReadOnlyList<LanguageStats> Languages,
    double? MedianMinutesToSolve);

public sealed record LanguageStats(LanguageId Language, int Students, int Submissions, int Accepted)
{
    /// <summary>Share of submissions in this language that were Accepted.</summary>
    public double SuccessRate => Submissions == 0 ? 0 : (double)Accepted / Submissions;
}

/// <summary>FR-T-22: two students whose Accepted programs for a problem are very alike.</summary>
public sealed record SimilarPair(int ProblemId, string ProblemCode, LanguageId Language, double Similarity,
    SimilarSide First, SimilarSide Second);

public sealed record SimilarSide(int SessionStudentId, string StudentNumber, string Name, long SubmissionId, DateTime SubmittedAt);

/// <param name="Compared">Accepted programs compared (short ones and fill-in answers aren't).</param>
public sealed record SimilarityReport(IReadOnlyList<SimilarPair> Pairs, int Compared, int TooShort, double Threshold);

/// <summary>FR-T-20: one moment in a student's work on a problem: a saved snapshot of their screen, or a submission.</summary>
public sealed record TimelineEvent(DateTime At, LanguageId Language, string Code, long? SubmissionId, Verdict? Verdict, decimal? Score)
{
    public bool IsSubmission => SubmissionId is not null;
}

public sealed record StudentTimeline(int SessionStudentId, string Name, IReadOnlyList<(int ProblemId, IReadOnlyList<TimelineEvent> Events)> Problems);

/// <summary>Results beyond the gradebook (spec 8.3): problem statistics, the similarity check and code playback.</summary>
public sealed class AnalyticsService(HasaLabDbContext db, GradebookService gradebook)
{
    public const double DefaultThreshold = 0.85;

    public async Task<IReadOnlyList<ProblemStats>> ProblemStatsAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        var session = await gradebook.GetSessionAsync(teacherId, labSessionId, ct);
        var problems = await gradebook.ProblemsAsync(session.ActivityId, ct);
        var joined = await db.SessionStudents.CountAsync(s => s.LabSessionId == labSessionId, ct);
        var subs = await db.Submissions.Where(s => s.SessionStudent.LabSessionId == labSessionId && s.Verdict != Verdict.Pending)
            .Select(s => new { s.SessionStudentId, s.ProblemId, s.LanguageId, s.Verdict, s.SubmittedAt })
            .ToListAsync(ct);

        return problems.Select(p =>
        {
            var mine = subs.Where(s => s.ProblemId == p.ProblemId).ToList();
            var attempted = mine.Select(s => s.SessionStudentId).Distinct().Count();
            var firstAccepted = mine.Where(s => s.Verdict == Verdict.Accepted).GroupBy(s => s.SessionStudentId).Select(g => g.Min(s => s.SubmittedAt)).ToList();
            var verdicts = mine.GroupBy(s => s.Verdict).ToDictionary(g => g.Key, g => g.Count());
            var common = verdicts.Where(v => v.Key != Verdict.Accepted).OrderByDescending(v => v.Value).ThenBy(v => v.Key).Select(v => (Verdict?)v.Key).FirstOrDefault()
                         ?? (verdicts.Count > 0 ? Verdict.Accepted : null);
            var languages = mine.GroupBy(s => s.LanguageId).OrderBy(g => g.Key)
                .Select(g => new LanguageStats(g.Key, g.Select(s => s.SessionStudentId).Distinct().Count(), g.Count(), g.Count(s => s.Verdict == Verdict.Accepted)))
                .ToList();
            double? median = null;
            if (session.StartedAt is { } start && firstAccepted.Count > 0)
            {
                var minutes = firstAccepted.Select(t => (t - start).TotalMinutes).Order().ToList();
                median = minutes.Count % 2 == 1 ? minutes[minutes.Count / 2] : (minutes[minutes.Count / 2 - 1] + minutes[minutes.Count / 2]) / 2;
            }
            return new ProblemStats(p.ProblemId, p.Code, p.Title, joined, attempted, firstAccepted.Count,
                joined == 0 ? 0 : (double)firstAccepted.Count / joined, attempted == 0 ? 0 : (double)mine.Count / attempted,
                common, verdicts, languages, median);
        }).ToList();
    }

    /// <summary>
    /// FR-T-22: compares every pair of students' latest Accepted programs for each problem, in the same language, and
    /// returns the pairs at or above <paramref name="threshold"/>, most alike first. A flag is a reason to look, not
    /// proof: short programs and fill-in answers aren't compared, and the starter code is left out.
    /// </summary>
    public async Task<SimilarityReport> SimilarityAsync(int teacherId, int labSessionId, double threshold = DefaultThreshold, CancellationToken ct = default)
    {
        var session = await gradebook.GetSessionAsync(teacherId, labSessionId, ct);
        var problems = await gradebook.ProblemsAsync(session.ActivityId, ct);
        var types = await db.Problems.Where(p => problems.Select(x => x.ProblemId).Contains(p.ProblemId))
            .Select(p => new { p.ProblemId, p.ProblemType }).ToDictionaryAsync(p => p.ProblemId, p => p.ProblemType, ct);
        var starters = await db.ProblemLanguages.Where(l => problems.Select(x => x.ProblemId).Contains(l.ProblemId))
            .Select(l => new { l.ProblemId, l.LanguageId, l.StarterCode }).ToListAsync(ct);
        var accepted = await db.Submissions
            .Where(s => s.SessionStudent.LabSessionId == labSessionId && s.Verdict == Verdict.Accepted)
            .Select(s => new
            {
                s.SubmissionId, s.SessionStudentId, s.ProblemId, s.LanguageId, s.SourceCode, s.SubmittedAt,
                s.SessionStudent.Student.StudentNumber, Name = s.SessionStudent.Student.LastName + ", " + s.SessionStudent.Student.FirstName,
            })
            .ToListAsync(ct);

        var pairs = new List<SimilarPair>();
        int compared = 0, tooShort = 0;
        foreach (var problem in problems)
        {
            if (types.GetValueOrDefault(problem.ProblemId) == ProblemType.FillBlanks) continue;   // answers are a few words by design
            var latest = accepted.Where(s => s.ProblemId == problem.ProblemId)
                .GroupBy(s => s.SessionStudentId).Select(g => g.OrderByDescending(s => s.SubmissionId).First()).ToList();
            foreach (var language in latest.GroupBy(s => s.LanguageId))
            {
                var starter = starters.FirstOrDefault(s => s.ProblemId == problem.ProblemId && s.LanguageId == language.Key)?.StarterCode;
                var shared = string.IsNullOrWhiteSpace(starter) ? null : CodeSimilarity.Fingerprints(starter, language.Key);
                var prints = language.Select(s => (Sub: s, Prints: CodeSimilarity.Fingerprints(s.SourceCode, language.Key))).ToList();
                compared += prints.Count;
                tooShort += prints.Count(p => (shared is null ? p.Prints.Count : p.Prints.Count(h => !shared.Contains(h))) < CodeSimilarity.MinimumFingerprints);
                for (var i = 0; i < prints.Count; i++)
                    for (var j = i + 1; j < prints.Count; j++)
                    {
                        if (CodeSimilarity.Compare(prints[i].Prints, prints[j].Prints, shared) is not { } similarity || similarity < threshold) continue;
                        var (a, b) = prints[i].Sub.SubmittedAt <= prints[j].Sub.SubmittedAt ? (prints[i].Sub, prints[j].Sub) : (prints[j].Sub, prints[i].Sub);
                        pairs.Add(new SimilarPair(problem.ProblemId, problem.Code, language.Key, Math.Round(similarity, 3),
                            new SimilarSide(a.SessionStudentId, a.StudentNumber, a.Name, a.SubmissionId, a.SubmittedAt),
                            new SimilarSide(b.SessionStudentId, b.StudentNumber, b.Name, b.SubmissionId, b.SubmittedAt)));
                    }
            }
        }
        return new SimilarityReport([.. pairs.OrderByDescending(p => p.Similarity).ThenBy(p => p.ProblemCode)], compared, tooShort, threshold);
    }

    /// <summary>The students who joined the session, for choosing whose work to play back.</summary>
    public async Task<IReadOnlyList<(int SessionStudentId, string StudentNumber, string Name)>> StudentsAsync(int teacherId, int labSessionId,
        CancellationToken ct = default)
    {
        await gradebook.GetSessionAsync(teacherId, labSessionId, ct);
        var rows = await db.SessionStudents.Where(s => s.LabSessionId == labSessionId)
            .OrderBy(s => s.Student.LastName).ThenBy(s => s.Student.FirstName)
            .Select(s => new { s.SessionStudentId, s.Student.StudentNumber, Name = s.Student.LastName + ", " + s.Student.FirstName })
            .ToListAsync(ct);
        return [.. rows.Select(r => (r.SessionStudentId, r.StudentNumber, r.Name))];
    }

    /// <summary>One submission's program (fill-in answers filled into the template), for comparing a flagged pair.</summary>
    public async Task<string> SubmissionCodeAsync(int teacherId, int labSessionId, long submissionId, CancellationToken ct = default)
    {
        await gradebook.GetSessionAsync(teacherId, labSessionId, ct);
        var sub = await db.Submissions.Where(s => s.SubmissionId == submissionId && s.SessionStudent.LabSessionId == labSessionId)
            .Select(s => new { s.ProblemId, s.LanguageId, s.SourceCode, s.Problem.ProblemType })
            .SingleOrDefaultAsync(ct) ?? throw new Accounts.AccountException(Protocol.ErrorCodes.NotFound, "That submission isn't in this session.", 404);
        if (sub.ProblemType != ProblemType.FillBlanks) return sub.SourceCode;
        var template = await db.ProblemLanguages.Where(l => l.ProblemId == sub.ProblemId && l.LanguageId == sub.LanguageId).Select(l => l.Template).SingleOrDefaultAsync(ct);
        return template is not null && SourceAssembler.ParseAnswers(sub.SourceCode) is { } answers ? SourceAssembler.FillBlanks(template, answers) : sub.SourceCode;
    }

    /// <summary>
    /// FR-T-20: a student's work in the session, problem by problem: the code snapshots taken while they typed (every 30 s
    /// when it changed) and their submissions, in time order. Fill-in submissions are shown as the filled-in program.
    /// </summary>
    public async Task<StudentTimeline> TimelineAsync(int teacherId, int labSessionId, int sessionStudentId, CancellationToken ct = default)
    {
        await gradebook.GetSessionAsync(teacherId, labSessionId, ct);   // ownership
        var seat = await db.SessionStudents.Where(s => s.SessionStudentId == sessionStudentId && s.LabSessionId == labSessionId)
            .Select(s => new { s.SessionStudentId, Name = s.Student.LastName + ", " + s.Student.FirstName })
            .SingleOrDefaultAsync(ct) ?? throw new Accounts.AccountException(Protocol.ErrorCodes.NotFound, "That student isn't in this session.", 404);
        var snapshots = await db.CodeSnapshots.Where(c => c.SessionStudentId == sessionStudentId)
            .Select(c => new { c.ProblemId, c.LanguageId, c.CapturedAt, c.SourceCode }).ToListAsync(ct);
        var submissions = await db.Submissions.Where(s => s.SessionStudentId == sessionStudentId)
            .Select(s => new { s.SubmissionId, s.ProblemId, s.LanguageId, s.SubmittedAt, s.SourceCode, s.Verdict, s.Score, s.Problem.ProblemType })
            .ToListAsync(ct);
        var templates = await db.ProblemLanguages.Where(l => submissions.Select(s => s.ProblemId).Contains(l.ProblemId) && l.Template != null)
            .Select(l => new { l.ProblemId, l.LanguageId, l.Template }).ToListAsync(ct);

        string Shown(int problemId, LanguageId language, ProblemType type, string code)
        {
            if (type != ProblemType.FillBlanks) return code;
            var template = templates.FirstOrDefault(t => t.ProblemId == problemId && t.LanguageId == language)?.Template;
            return template is not null && SourceAssembler.ParseAnswers(code) is { } answers ? SourceAssembler.FillBlanks(template, answers) : code;
        }

        var events = snapshots.Select(c => (c.ProblemId, Event: new TimelineEvent(c.CapturedAt, c.LanguageId, c.SourceCode, null, null, null)))
            .Concat(submissions.Select(s => (s.ProblemId, Event: new TimelineEvent(s.SubmittedAt, s.LanguageId, Shown(s.ProblemId, s.LanguageId, s.ProblemType, s.SourceCode),
                s.SubmissionId, s.Verdict, s.Score))));
        var byProblem = events.GroupBy(e => e.ProblemId).OrderBy(g => g.Key)
            .Select(g => (g.Key, (IReadOnlyList<TimelineEvent>)[.. g.Select(e => e.Event).OrderBy(e => e.At).ThenBy(e => e.IsSubmission)]))
            .ToList();
        return new StudentTimeline(seat.SessionStudentId, seat.Name, byProblem);
    }
}
