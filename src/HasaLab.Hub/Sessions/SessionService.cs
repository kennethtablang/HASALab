using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Security;
using HasaLab.Protocol;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Sessions;

/// <summary>
/// Live sessions (§8.2): start one for a section and activity with a 6-digit PIN (FR-T-09), let students join, and
/// send teacher controls (lock, broadcast, end) to everyone in it.
/// </summary>
public sealed class SessionService(HasaLabDbContext db, IHubContext<LabHub, ILabHubClient> hub, TimeProvider clock,
    ConnectionRegistry connections, LiveSessionState live, LabEvents events)
{
    public static string GroupName(int labSessionId) => $"session-{labSessionId}";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<LabSession> StartAsync(int teacherId, int activityId, int sectionId, CancellationToken ct = default)
    {
        var activity = await db.Activities.SingleOrDefaultAsync(a => a.ActivityId == activityId && a.TeacherId == teacherId, ct)
                       ?? throw new AccountException(ErrorCodes.NotFound, "That activity was not found.", 404);
        if (!await db.Sections.AnyAsync(s => s.SectionId == sectionId && s.TeacherId == teacherId, ct))
            throw new AccountException(ErrorCodes.NotFound, "That section was not found.", 404);

        string pin;
        do pin = Codes.Pin();
        while (await db.LabSessions.AnyAsync(s => s.SessionPin == pin && s.Status != LabSessionStatus.Ended, ct));

        var session = new LabSession
        {
            ActivityId = activity.ActivityId, SectionId = sectionId, SessionPin = pin, Status = LabSessionStatus.Live, StartedAt = Now,
        };
        db.LabSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return session;
    }

    public const string EndingReason = "The session is ending. Your last code is being submitted.";
    public const string ForcedReason = "Your instructor asked for your code now. It's being submitted.";
    public const string TimeUpReason = "Time is up. Your last code is being submitted.";

    /// <summary>
    /// FR-T-17: ends the session. Students are first told to submit their last code (accepted for a short grace period
    /// after the end), then the session ends on every PC.
    /// </summary>
    public async Task EndAsync(int teacherId, int labSessionId, string summary, CancellationToken ct = default)
    {
        var session = await OwnAsync(teacherId, labSessionId, ct);
        if (session.Status == LabSessionStatus.Ended) return;
        if (session.PausedAt is { } paused) session.PausedSeconds += (int)(Now - paused).TotalSeconds;
        session.PausedAt = null;
        session.Status = LabSessionStatus.Ended;
        session.EndedAt = Now;
        await db.SaveChangesAsync(ct);
        var group = hub.Clients.Group(GroupName(labSessionId));
        await group.ForceSubmit(EndingReason);
        await group.SessionEnded(summary);
        live.EndSession(labSessionId);
        events.RaiseSessionEnded(labSessionId);
    }

    /// <summary>
    /// FR-T-18 Emergency Release All: every connected student PC in this teacher's sessions drops its lockdown at once,
    /// whatever state the sessions are in. Sessions go on (unlocked); PCs that aren't connected release themselves after 3 minutes without HASA Hub,
    /// or with the offline unlock code. Returns how many PCs were told.
    /// </summary>
    public async Task<int> EmergencyReleaseAllAsync(int teacherId, CancellationToken ct = default)
    {
        if (!await db.Teachers.AnyAsync(t => t.TeacherId == teacherId, ct))
            throw new AccountException(ErrorCodes.NotFound, "Teacher not found.", 404);
        // Only this teacher's sessions (any state): other teachers' classes on the same Hub aren't touched.
        var mine = (await db.LabSessions.Where(s => s.Activity.TeacherId == teacherId).Select(s => s.LabSessionId).ToListAsync(ct)).ToHashSet();
        var targets = connections.All.Where(e => e.LabSessionId is { } session && mine.Contains(session)).Select(e => e.ConnectionId).ToList();
        if (targets.Count > 0) await hub.Clients.Clients(targets).ReleaseLockdown("Your instructor released the lockdown on every PC.");
        return targets.Count;
    }

    // ── Timer (FR-T-16) ──────────────────────────────────────────────────────────────────────

    public async Task<SessionTimer> PauseAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        var session = await OwnAsync(teacherId, labSessionId, ct);
        if (session.Status != LabSessionStatus.Live) throw new AccountException(ErrorCodes.InvalidRequest, "Only a running session can be paused.");
        session.Status = LabSessionStatus.Paused;
        session.PausedAt = Now;
        await db.SaveChangesAsync(ct);
        return await PushTimerAsync(session, ct);
    }

    public async Task<SessionTimer> ResumeAsync(int teacherId, int labSessionId, CancellationToken ct = default)
    {
        var session = await OwnAsync(teacherId, labSessionId, ct);
        if (session.Status != LabSessionStatus.Paused) throw new AccountException(ErrorCodes.InvalidRequest, "The session isn't paused.");
        session.PausedSeconds += (int)(Now - (session.PausedAt ?? Now)).TotalSeconds;
        session.PausedAt = null;
        session.Status = LabSessionStatus.Live;
        await db.SaveChangesAsync(ct);
        return await PushTimerAsync(session, ct);
    }

    /// <summary>Adds minutes to the time limit. If time had run out, students can submit normally again.</summary>
    public async Task<SessionTimer> ExtendAsync(int teacherId, int labSessionId, int minutes, CancellationToken ct = default)
    {
        if (minutes is < 1 or > 240) throw new AccountException(ErrorCodes.InvalidRequest, "Extend by 1 to 240 minutes.");
        var session = await OwnAsync(teacherId, labSessionId, ct);
        if (session.Status == LabSessionStatus.Ended) throw new AccountException(ErrorCodes.InvalidRequest, "The session has ended.");
        if (session.Activity.DurationMinutes is null) throw new AccountException(ErrorCodes.InvalidRequest, "This activity has no time limit to extend.");
        session.ExtraMinutes += minutes;
        session.TimeUpAt = null;
        await db.SaveChangesAsync(ct);
        return await PushTimerAsync(session, ct);
    }

    public SessionTimer TimerOf(LabSession session) =>
        SessionTime.Timer(session.StartedAt, session.Activity.DurationMinutes, session.ExtraMinutes, session.PausedSeconds, session.PausedAt, session.Status, Now);

    private async Task<SessionTimer> PushTimerAsync(LabSession session, CancellationToken ct)
    {
        var timer = TimerOf(session);
        await hub.Clients.Group(GroupName(session.LabSessionId)).TimerUpdated(timer);
        events.RaiseTimerChanged(session.LabSessionId);
        return timer;
    }

    // ── Screens, messages and final code: everyone, or one student (FR-T-14) ─────────────────

    /// <param name="sessionStudentId">One student's seat, or null for everyone.</param>
    public async Task LockScreensAsync(int teacherId, int labSessionId, string? message, int? sessionStudentId = null, CancellationToken ct = default)
    {
        await OwnAsync(teacherId, labSessionId, ct);
        if (sessionStudentId is { } seat)
        {
            await SeatAsync(labSessionId, seat, ct);
            live.SetSeatScreen(labSessionId, seat, new ScreenState(true, message));
            if (connections.FindBySeat(seat) is { } entry) await hub.Clients.Client(entry.ConnectionId).LockScreen(message);
            return;
        }
        live.LockAll(labSessionId, message);
        await hub.Clients.Group(GroupName(labSessionId)).LockScreen(message);
    }

    public async Task UnlockScreensAsync(int teacherId, int labSessionId, int? sessionStudentId = null, CancellationToken ct = default)
    {
        await OwnAsync(teacherId, labSessionId, ct);
        if (sessionStudentId is { } seat)
        {
            await SeatAsync(labSessionId, seat, ct);
            live.SetSeatScreen(labSessionId, seat, new ScreenState(false, null));
            if (connections.FindBySeat(seat) is { } entry) await hub.Clients.Client(entry.ConnectionId).UnlockScreen();
            return;
        }
        live.UnlockAll(labSessionId);
        await hub.Clients.Group(GroupName(labSessionId)).UnlockScreen();
    }

    public async Task BroadcastAsync(int teacherId, int labSessionId, string message, BroadcastSeverity severity, int? sessionStudentId = null,
        CancellationToken ct = default)
    {
        await OwnAsync(teacherId, labSessionId, ct);
        if (sessionStudentId is { } seat)
        {
            await hub.Clients.Client(await OnlineSeatAsync(labSessionId, seat, ct)).Broadcast(message, severity);
            return;
        }
        await hub.Clients.Group(GroupName(labSessionId)).Broadcast(message, severity);
    }

    /// <summary>FR-T-14: asks for the last code now (everyone, or one student); it is judged like a submission.</summary>
    public async Task ForceSubmitAsync(int teacherId, int labSessionId, int? sessionStudentId = null, CancellationToken ct = default)
    {
        var session = await OwnAsync(teacherId, labSessionId, ct);
        if (session.Status == LabSessionStatus.Ended) throw new AccountException(ErrorCodes.InvalidRequest, "The session has ended.");
        if (sessionStudentId is { } seat)
        {
            await hub.Clients.Client(await OnlineSeatAsync(labSessionId, seat, ct)).ForceSubmit(ForcedReason);
            return;
        }
        await hub.Clients.Group(GroupName(labSessionId)).ForceSubmit(ForcedReason);
    }

    /// <summary>
    /// FR-T-14 / §10.2: lifts the student's Privacy Shield (one problem, or all when <paramref name="problemId"/> is
    /// null), e.g. to go over their code together. The student needs to be online.
    /// </summary>
    public async Task RevealShieldAsync(int teacherId, int labSessionId, int sessionStudentId, int? problemId = null, CancellationToken ct = default)
    {
        await OwnAsync(teacherId, labSessionId, ct);
        await hub.Clients.Client(await OnlineSeatAsync(labSessionId, sessionStudentId, ct)).RevealProblem(problemId);
    }

    /// <summary>FR-T-14 Kick: the student leaves the session and can't rejoin until re-admitted. Their work so far stays.</summary>
    public async Task RemoveStudentAsync(int teacherId, int labSessionId, int sessionStudentId, CancellationToken ct = default)
    {
        await OwnAsync(teacherId, labSessionId, ct);
        var seat = await SeatAsync(labSessionId, sessionStudentId, ct);
        seat.IsRemoved = true;
        await db.SaveChangesAsync(ct);
        if (connections.FindBySeat(sessionStudentId) is { } entry)
        {
            await hub.Clients.Client(entry.ConnectionId).SessionEnded("Your instructor removed you from this session.");
            await hub.Groups.RemoveFromGroupAsync(entry.ConnectionId, GroupName(labSessionId), ct);
            entry.LabSessionId = null;
            entry.SessionStudentId = null;
            entry.ActiveProblemId = null;
            events.RaiseStudentDisconnected(labSessionId, sessionStudentId);
        }
    }

    public async Task ReadmitStudentAsync(int teacherId, int labSessionId, int sessionStudentId, CancellationToken ct = default)
    {
        await OwnAsync(teacherId, labSessionId, ct);
        var seat = await SeatAsync(labSessionId, sessionStudentId, ct);
        seat.IsRemoved = false;
        await db.SaveChangesAsync(ct);
    }

    private async Task<LabSession> OwnAsync(int teacherId, int labSessionId, CancellationToken ct) =>
        await db.LabSessions.Include(s => s.Activity).SingleOrDefaultAsync(s => s.LabSessionId == labSessionId && s.Activity.TeacherId == teacherId, ct)
        ?? throw new AccountException(ErrorCodes.SessionNotFound, "That session was not found.", 404);

    private async Task<SessionStudent> SeatAsync(int labSessionId, int sessionStudentId, CancellationToken ct) =>
        await db.SessionStudents.Include(s => s.Student).SingleOrDefaultAsync(s => s.SessionStudentId == sessionStudentId && s.LabSessionId == labSessionId, ct)
        ?? throw new AccountException(ErrorCodes.NotFound, "That student isn't in this session.", 404);

    private async Task<string> OnlineSeatAsync(int labSessionId, int sessionStudentId, CancellationToken ct)
    {
        var seat = await SeatAsync(labSessionId, sessionStudentId, ct);
        return connections.FindBySeat(sessionStudentId)?.ConnectionId
               ?? throw new AccountException(ErrorCodes.InvalidRequest, $"{seat.Student.DisplayName} isn't connected right now.");
    }

    // ── Student side ─────────────────────────────────────────────────────────────────────────────

    public sealed record JoinOutcome(JoinSessionResult Result, SessionStudent Seat, Student Student);

    /// <summary>
    /// Joins the live (or paused) session with this PIN. The student must be an active record of the session's section.
    /// Joining again (e.g. after a restart) reuses the same seat.
    /// </summary>
    public async Task<JoinOutcome> JoinAsync(int userId, string pin, string? machineName, string? ipAddress, CancellationToken ct = default)
    {
        pin = (pin ?? "").Trim();
        var session = await db.LabSessions
            .Include(s => s.Activity)
            .Include(s => s.Section)
            .SingleOrDefaultAsync(s => s.SessionPin == pin && (s.Status == LabSessionStatus.Live || s.Status == LabSessionStatus.Paused), ct)
            ?? throw new HubException("No live session has that PIN. Check the PIN on the projector.");
        var student = await db.Students.SingleOrDefaultAsync(s => s.UserId == userId && s.SectionId == session.SectionId && s.IsActive, ct)
            ?? throw new HubException($"You're not enrolled in {session.Section.Code}, so you can't join this session.");

        var seat = await db.SessionStudents.SingleOrDefaultAsync(s => s.LabSessionId == session.LabSessionId && s.StudentId == student.StudentId, ct);
        if (seat?.IsRemoved == true)
            throw new HubException("Your instructor removed you from this session. Ask them to let you back in.");
        if (seat is null)
        {
            seat = new SessionStudent { LabSessionId = session.LabSessionId, StudentId = student.StudentId, JoinedAt = Now };
            db.SessionStudents.Add(seat);
        }
        seat.MachineName = machineName;
        seat.IpAddress = ipAddress;
        seat.LastHeartbeatAt = Now;
        await db.SaveChangesAsync(ct);

        var activity = session.Activity;
        var info = new SessionInfo(session.LabSessionId, activity.Title, session.Section.Code,
            session.StartedAt is { } started ? new DateTimeOffset(started, TimeSpan.Zero) : null, activity.DurationMinutes,
            new SessionPolicies(activity.AllowExternalPaste, activity.AllowAutoComplete, activity.ShieldTrigger, activity.IdleShieldSeconds, activity.StrictLockdown),
            TimerOf(session));
        var standings = await Judging.SubmissionService.StandingsAsync(db, seat.SessionStudentId, ct);
        var problems = await LoadProblemsAsync(activity.ActivityId, ct);
        live.SetActivityProblems(session.LabSessionId, problems.Select(p => p.ProblemId).ToHashSet());
        var screen = live.ScreenOf(session.LabSessionId, seat.SessionStudentId);
        return new JoinOutcome(new JoinSessionResult(info, problems, standings, screen.Locked ? new ScreenLock(screen.Message) : null), seat, student);
    }

    /// <summary>
    /// The activity's problems as sent to student PCs (§15.2): only sample tests, and never the reference solution.
    /// Projected straight from the database, so hidden data isn't even loaded.
    /// </summary>
    public async Task<IReadOnlyList<StudentProblem>> LoadProblemsAsync(int activityId, CancellationToken ct = default)
    {
        var rows = await db.ActivityProblems
            .Where(ap => ap.ActivityId == activityId)
            .OrderBy(ap => ap.SortOrder)
            .AsSplitQuery()   // samples and languages in their own queries, not samples × languages rows
            .Select(ap => new
            {
                ap.Points, ap.SortOrder, ap.AllowedLanguagesMask,
                ap.Problem.ProblemId, ap.Problem.Title, ap.Problem.StatementMarkdown, TopicCode = ap.Problem.Topic.Code,
                TopicTitle = ap.Problem.Topic.Title, ap.Problem.DifficultyId, ap.Problem.ProblemType, ap.Problem.TimeLimitMs, ap.Problem.MemoryLimitMb,
                DifficultyName = ap.Problem.Difficulty.Name, DifficultyColor = ap.Problem.Difficulty.ColorHex,
                Samples = ap.Problem.TestCases.Where(t => t.IsSample).OrderBy(t => t.SortOrder)
                    .Select(t => new StudentSample(t.Input, t.ExpectedOutput, t.CompareMode)).ToList(),
                Languages = ap.Problem.Languages
                    .Select(l => new StudentProblemLanguage(l.LanguageId, l.StarterCode, l.Template, l.HarnessCode,
                        l.Blanks.Where(b => b.Hint != null).OrderBy(b => b.BlankNo).Select(b => new BlankHint(b.BlankNo, b.Hint!)).ToList())).ToList(),
            })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var link = new ActivityProblem { AllowedLanguagesMask = r.AllowedLanguagesMask };
            return new StudentProblem(r.ProblemId, r.Title, r.StatementMarkdown, r.TopicCode, r.TopicTitle, r.DifficultyId, r.ProblemType,
                r.TimeLimitMs, r.MemoryLimitMb, r.Points, r.SortOrder, r.Samples,
                r.Languages.Where(l => link.AllowsLanguage(l.Language)).OrderBy(l => l.Language).ToList(), r.DifficultyName, r.DifficultyColor);
        }).ToList();
    }

    public async Task HeartbeatAsync(int sessionStudentId, CancellationToken ct = default) =>
        await db.SessionStudents.Where(s => s.SessionStudentId == sessionStudentId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.LastHeartbeatAt, Now), ct);
}
