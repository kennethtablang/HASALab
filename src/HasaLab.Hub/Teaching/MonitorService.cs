using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

public enum SeatState { NotJoined, Online, Offline }

/// <summary>One student's tile in HASA Console's live view (FR-T-11).</summary>
public sealed record SeatStatus(
    int StudentId,
    string StudentNumber,
    string Name,
    int? SessionStudentId,
    string? MachineName,
    SeatState State,
    int? ActiveProblemId,
    int Solved,
    int Attempts,
    decimal Score,
    Verdict? LastVerdict,
    int? LastVerdictProblemId,
    LanguageId? Language = null,
    int Violations = 0,
    bool IsLocked = false,
    bool IsRemoved = false,
    string? LastRun = null,
    LockdownStatus? Lockdown = null);

/// <summary>FR-T-12: one student's screen as last reported, and their latest local Run.</summary>
public sealed record LiveCodeView(int SessionStudentId, string StudentName, string? MachineName, LiveCode? Code, MirroredRun? Run);

/// <summary>A line of the violation feed (FR-T-15).</summary>
public sealed record ViolationRow(int SessionStudentId, string StudentName, ViolationType Type, string? Details, DateTime OccurredAt);

/// <summary>FR-T-10: where each PC sits in the lab, by machine name. Rows and columns of the grid, 1-based positions.</summary>
public sealed record SeatLayout(int Rows, int Columns, IReadOnlyDictionary<string, SeatPosition> Seats)
{
    public static SeatLayout Empty { get; } = new(5, 8, new Dictionary<string, SeatPosition>());
}

public sealed record SeatPosition(int Row, int Column);

public sealed record SessionMonitorSnapshot(SessionSummary Session, IReadOnlyList<GradebookProblem> Problems, IReadOnlyList<SeatStatus> Seats);

/// <summary>
/// The live state of a session: every active student of the section, whether they joined, are online now, what
/// they're working on and how they're doing. HASA Console loads this once and then follows <see cref="LabEvents"/>.
/// </summary>
public sealed class MonitorService(HasaLabDbContext db, GradebookService gradebook, ConnectionRegistry connections, LiveSessionState live)
{
    public async Task<SessionMonitorSnapshot> SnapshotAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        var session = await gradebook.GetSessionAsync(teacherId, labSessionId, ct);
        var problems = await gradebook.ProblemsAsync(session.ActivityId, ct);

        var students = await db.Students.Where(s => s.SectionId == session.SectionId && s.IsActive)
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.StudentNumber)
            .Select(s => new { s.StudentId, s.StudentNumber, Name = s.LastName + ", " + s.FirstName, s.UserId })
            .ToListAsync(ct);
        var seats = await db.SessionStudents.Where(s => s.LabSessionId == labSessionId)
            .Select(s => new { s.SessionStudentId, s.StudentId, s.MachineName, s.IsRemoved })
            .ToDictionaryAsync(s => s.StudentId, ct);
        var violations = await db.Violations.Where(v => v.SessionStudent.LabSessionId == labSessionId)
            .GroupBy(v => v.SessionStudentId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(v => v.Key, v => v.Count, ct);
        var submissions = await db.Submissions.Where(s => s.SessionStudent.LabSessionId == labSessionId && s.Verdict != Verdict.Pending)
            .OrderBy(s => s.SubmissionId)
            .Select(s => new { s.SessionStudentId, s.ProblemId, s.Verdict, s.Score })
            .ToListAsync(ct);

        var result = students.Select(st =>
        {
            if (!seats.TryGetValue(st.StudentId, out var seat))
                return new SeatStatus(st.StudentId, st.StudentNumber, st.Name, null, null, SeatState.NotJoined, null, 0, 0, 0m, null, null);
            var online = st.UserId is { } userId && connections.FindByUser(userId) is { } entry && entry.SessionStudentId == seat.SessionStudentId
                ? entry
                : null;
            var mine = submissions.Where(s => s.SessionStudentId == seat.SessionStudentId).ToList();
            var last = mine.LastOrDefault();
            var score = mine.GroupBy(s => s.ProblemId).Sum(g => g.Max(s => s.Score));
            var (code, run) = live.Live(seat.SessionStudentId);
            return new SeatStatus(st.StudentId, st.StudentNumber, st.Name, seat.SessionStudentId, online?.MachineName ?? seat.MachineName,
                online is null ? SeatState.Offline : SeatState.Online, online?.ActiveProblemId,
                mine.Where(s => s.Verdict == Verdict.Accepted).Select(s => s.ProblemId).Distinct().Count(), mine.Count, score,
                last?.Verdict, last?.ProblemId,
                code?.Language, violations.GetValueOrDefault(seat.SessionStudentId), live.ScreenOf(labSessionId, seat.SessionStudentId).Locked,
                seat.IsRemoved, run is null ? null : $"Run {run.Passed}/{run.Total}", online?.Lockdown);
        }).ToList();
        return new SessionMonitorSnapshot(session, problems, result);
    }

    /// <summary>FR-T-12: the code on these students' screens (live view and Focus Wall). Seats outside the session are skipped.</summary>
    public async Task<IReadOnlyList<LiveCodeView>> LiveCodeAsync(int teacherId, int labSessionId, IReadOnlyCollection<int> sessionStudentIds,
        CancellationToken ct = default)
    {
        await gradebook.GetSessionAsync(teacherId, labSessionId, ct);   // ownership
        var ids = sessionStudentIds.ToList();
        var seats = await db.SessionStudents.Where(s => s.LabSessionId == labSessionId && ids.Contains(s.SessionStudentId))
            .Select(s => new { s.SessionStudentId, Name = s.Student.LastName + ", " + s.Student.FirstName, s.MachineName })
            .ToListAsync(ct);
        return seats.Select(s =>
        {
            var (code, run) = live.Live(s.SessionStudentId);
            return new LiveCodeView(s.SessionStudentId, s.Name, connections.FindBySeat(s.SessionStudentId)?.MachineName ?? s.MachineName, code, run);
        }).ToList();
    }

    /// <summary>FR-T-15: the session's violations, newest first.</summary>
    public async Task<IReadOnlyList<ViolationRow>> ViolationsAsync(int teacherId, int labSessionId, int take = 200, CancellationToken ct = default)
    {
        await gradebook.GetSessionAsync(teacherId, labSessionId, ct);
        return await db.Violations.Where(v => v.SessionStudent.LabSessionId == labSessionId)
            .OrderByDescending(v => v.OccurredAt).Take(take)
            .Select(v => new ViolationRow(v.SessionStudentId, v.SessionStudent.Student.LastName + ", " + v.SessionStudent.Student.FirstName,
                v.Type, v.Details, v.OccurredAt))
            .ToListAsync(ct);
    }

    // ── Seat map layout (FR-T-10), one per lab ──────────────────────────────────────────

    public const string SeatLayoutKey = "Console.SeatLayout";
    public const int MaxGrid = 20;

    public async Task<SeatLayout> GetSeatLayoutAsync(CancellationToken ct = default)
    {
        var json = await db.AppSettings.Where(a => a.Key == SeatLayoutKey).Select(a => a.Value).SingleOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(json)) return SeatLayout.Empty;
        try
        {
            return Normalize(System.Text.Json.JsonSerializer.Deserialize<SeatLayout>(json, JsonOptions)) ?? SeatLayout.Empty;
        }
        catch (System.Text.Json.JsonException)
        {
            return SeatLayout.Empty;
        }
    }

    /// <summary>Saves the layout: grid size 1–20, PCs inside the grid, one PC per cell (case-insensitive names).</summary>
    public async Task<SeatLayout> SaveSeatLayoutAsync(int teacherId, SeatLayout layout, CancellationToken ct = default)
    {
        if (!await db.Teachers.AnyAsync(t => t.TeacherId == teacherId, ct)) throw new AccountException(ErrorCodes.NotFound, "Teacher not found.", 404);
        var clean = Normalize(layout) ?? throw new AccountException(ErrorCodes.InvalidRequest, "That seat layout isn't valid.");
        var json = System.Text.Json.JsonSerializer.Serialize(clean, JsonOptions);
        var row = await db.AppSettings.SingleOrDefaultAsync(a => a.Key == SeatLayoutKey, ct);
        if (row is null) db.AppSettings.Add(new Core.Entities.AppSetting { Key = SeatLayoutKey, Value = json });
        else row.Value = json;
        await db.SaveChangesAsync(ct);
        return clean;
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web);

    private static SeatLayout? Normalize(SeatLayout? layout)
    {
        if (layout is null || layout.Rows is < 1 or > MaxGrid || layout.Columns is < 1 or > MaxGrid) return null;
        var seats = new Dictionary<string, SeatPosition>(StringComparer.OrdinalIgnoreCase);
        var taken = new HashSet<(int, int)>();
        foreach (var (machine, at) in layout.Seats ?? new Dictionary<string, SeatPosition>())
        {
            var name = (machine ?? "").Trim();
            if (name.Length is 0 or > 50 || at is null || at.Row < 1 || at.Row > layout.Rows || at.Column < 1 || at.Column > layout.Columns) continue;
            if (seats.ContainsKey(name) || !taken.Add((at.Row, at.Column))) continue;
            seats[name] = at;
        }
        return new SeatLayout(layout.Rows, layout.Columns, seats);
    }
}
