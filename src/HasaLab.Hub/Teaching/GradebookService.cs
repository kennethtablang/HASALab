using System.Globalization;
using System.Linq.Expressions;
using HasaLab.Core.Entities;
using System.Text;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>A lab session in HASA Console's lists.</summary>
public sealed record SessionSummary(int LabSessionId, int ActivityId, string ActivityTitle, int SectionId, string SectionCode,
    LabSessionStatus Status, string SessionPin, DateTime? StartedAt, DateTime? EndedAt, int? DurationMinutes, int Joined,
    int ExtraMinutes = 0, int PausedSeconds = 0, DateTime? PausedAt = null)
{
    public bool IsPaused => Status == LabSessionStatus.Paused;

    /// <summary>Time left (pauses and extensions included); null for an untimed activity.</summary>
    public TimeSpan? Remaining(DateTime utcNow) => Sessions.SessionTime.Remaining(StartedAt, DurationMinutes, ExtraMinutes, PausedSeconds, PausedAt, utcNow);

    public TimeSpan Elapsed(DateTime utcNow) => Sessions.SessionTime.Elapsed(StartedAt, PausedSeconds, PausedAt, utcNow);
}

public sealed record GradebookProblem(int ProblemId, string Code, string Title, decimal Points);

/// <param name="BestScore">Null = never submitted.</param>
public sealed record GradebookCell(decimal? BestScore, int Attempts, bool Solved, DateTime? FirstAcceptedAt, LanguageId? Language);

public sealed record GradebookRow(int StudentId, string StudentNumber, string Name, bool Joined, IReadOnlyList<GradebookCell> Cells)
{
    public decimal Total => Cells.Sum(c => c.BestScore ?? 0m);
}

/// <summary>FR-T-19: every active student of the section × every problem; best score counts (the §14.3 rule).</summary>
public sealed record Gradebook(SessionSummary Session, IReadOnlyList<GradebookProblem> Problems, IReadOnlyList<GradebookRow> Rows)
{
    public decimal MaxTotal => Problems.Sum(p => p.Points);

    /// <summary>FR-T-23 (CSV; opens in Excel). Blank = didn't submit; "absent" = never joined.</summary>
    public string ToCsv()
    {
        var csv = new StringBuilder();
        var header = new List<string> { "Student No.", "Name" };
        foreach (var p in Problems) header.AddRange([$"{p.Code} {p.Title} ({Num(p.Points)})", $"{p.Code} attempts"]);
        header.AddRange([$"Total ({Num(MaxTotal)})", "Status"]);
        csv.AppendLine(string.Join(",", header.Select(Quote)));
        foreach (var row in Rows)
        {
            var cells = new List<string> { row.StudentNumber, row.Name };
            foreach (var c in row.Cells) cells.AddRange([c.BestScore is { } s ? Num(s) : "", c.Attempts.ToString(CultureInfo.InvariantCulture)]);
            cells.AddRange([Num(row.Total), row.Joined ? "joined" : "absent"]);
            csv.AppendLine(string.Join(",", cells.Select(Quote)));
        }
        return csv.ToString();
    }

    private static string Num(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>RFC 4180 quoting; a leading = + - @ is prefixed with ' so spreadsheet apps don't run it as a formula.</summary>
    private static string Quote(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0]) && !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}

/// <summary>Sessions and their gradebooks (FR-T-19, FR-T-23).</summary>
public sealed class GradebookService(HasaLabDbContext db)
{
    public Task<List<SessionSummary>> ListSessionsAsync(int teacherId, CancellationToken ct = default) =>
        Owned(teacherId).OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.LabSessionId).Select(Summary).ToListAsync(ct);

    /// <summary>The teacher's newest live or paused session, to reopen after HASA Console restarts.</summary>
    public Task<SessionSummary?> CurrentSessionAsync(int teacherId, CancellationToken ct = default) =>
        Owned(teacherId).Where(s => s.Status == LabSessionStatus.Live || s.Status == LabSessionStatus.Paused)
            .OrderByDescending(s => s.LabSessionId).Select(Summary).FirstOrDefaultAsync(ct);

    public async Task<SessionSummary> GetSessionAsync(int teacherId, int labSessionId, CancellationToken ct = default) =>
        await Owned(teacherId).Where(s => s.LabSessionId == labSessionId).Select(Summary).SingleOrDefaultAsync(ct)
        ?? throw new AccountException(ErrorCodes.SessionNotFound, "That session was not found.", 404);

    public async Task<IReadOnlyList<GradebookProblem>> ProblemsAsync(int activityId, CancellationToken ct = default)
    {
        var rows = await db.ActivityProblems.Where(ap => ap.ActivityId == activityId).OrderBy(ap => ap.SortOrder)
            .Select(ap => new { ap.ProblemId, ap.Problem.ExternalKey, ap.Problem.Title, ap.Points })
            .ToListAsync(ct);
        return rows.Select(r => new GradebookProblem(r.ProblemId, ProblemCatalog.CodeOf(r.ExternalKey, r.ProblemId), r.Title, r.Points)).ToList();
    }

    public async Task<Gradebook> GetAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(teacherId, labSessionId, ct);
        var problems = await ProblemsAsync(session.ActivityId, ct);

        var students = await db.Students.Where(s => s.SectionId == session.SectionId && s.IsActive)
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.StudentNumber)
            .Select(s => new { s.StudentId, s.StudentNumber, Name = s.LastName + ", " + s.FirstName })
            .ToListAsync(ct);
        var joined = await db.SessionStudents.Where(s => s.LabSessionId == labSessionId).Select(s => s.StudentId).ToListAsync(ct);
        var submissions = await db.Submissions
            .Where(s => s.SessionStudent.LabSessionId == labSessionId && s.Verdict != Verdict.Pending)
            .Select(s => new { s.SessionStudent.StudentId, s.ProblemId, s.Score, s.Verdict, s.SubmittedAt, s.LanguageId, s.SubmissionId })
            .ToListAsync(ct);

        var rows = students.Select(st =>
        {
            var mine = submissions.Where(s => s.StudentId == st.StudentId).ToList();
            var cells = problems.Select(p =>
            {
                var attempts = mine.Where(s => s.ProblemId == p.ProblemId).ToList();
                if (attempts.Count == 0) return new GradebookCell(null, 0, false, null, null);
                var best = attempts.OrderByDescending(s => s.Score).ThenBy(s => s.SubmissionId).First();
                var firstAccepted = attempts.Where(s => s.Verdict == Verdict.Accepted).Min(s => (DateTime?)s.SubmittedAt);
                return new GradebookCell(best.Score, attempts.Count, firstAccepted is not null, firstAccepted, best.LanguageId);
            }).ToList();
            return new GradebookRow(st.StudentId, st.StudentNumber, st.Name, joined.Contains(st.StudentId), cells);
        }).ToList();
        return new Gradebook(session, problems, rows);
    }

    private IQueryable<LabSession> Owned(int teacherId) => db.LabSessions.Where(s => s.Activity.TeacherId == teacherId);

    private static readonly Expression<Func<LabSession, SessionSummary>> Summary = s => new SessionSummary(s.LabSessionId, s.ActivityId,
        s.Activity.Title, s.SectionId, s.Section.Code, s.Status, s.SessionPin, s.StartedAt, s.EndedAt, s.Activity.DurationMinutes, s.Students.Count,
        s.ExtraMinutes, s.PausedSeconds, s.PausedAt);
}
