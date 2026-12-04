using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Hub.Judging;
using HasaLab.Hub.Security;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub;

/// <summary>
/// The SignalR hub at <c>/hubs/lab</c> (§15). Every connection carries a JWT; accounts that still have to change their
/// password can't connect. One connection per account (§3.3).
/// </summary>
[Authorize]
public sealed class LabHub(ConnectionRegistry connections, SessionService sessions, SubmissionService submissions, LabEvents events,
    LiveSessionState live, IDbContextFactory<HasaLabDbContext> dbFactory, TimeProvider clock)
    : Hub<ILabHubClient>, ILabHubServer
{
    public override async Task OnConnectedAsync()
    {
        if (Context.User?.FindFirst(HasaClaims.MustChangePassword) is not null)
        {
            Context.Abort();
            return;
        }
        var previous = connections.Add(Context.User!.GetUserId(), Context);
        // HASA Student puts its PC name in the hub URL (?machine=CL2-PC14), so it is known before Register.
        if (Context.GetHttpContext()?.Request.Query["machine"].ToString() is { Length: > 0 } machine
            && connections.Get(Context.ConnectionId) is { } entry)
            entry.MachineName = Clip(machine, 50);
        if (previous is not null)
        {
            await Clients.Client(previous.ConnectionId).SignedOutElsewhere(MachineName ?? "another computer");
            previous.Context.Abort();
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (connections.Remove(Context.ConnectionId) is { LabSessionId: { } session, SessionStudentId: { } seat })
            events.RaiseStudentDisconnected(session, seat);
        await base.OnDisconnectedAsync(exception);
    }

    public Task Register(string machineName, string appVersion)
    {
        if (connections.Get(Context.ConnectionId) is { } entry)
        {
            entry.MachineName = Clip(machineName, 50);
            entry.AppVersion = Clip(appVersion, 30);
        }
        return Task.CompletedTask;
    }

    [Authorize(Roles = nameof(UserRole.Student))]
    public async Task<JoinSessionResult> JoinSession(string sessionPin)
    {
        var entry = connections.Get(Context.ConnectionId) ?? throw new HubException("Reconnect and try again.");
        var ip = Context.Features.Get<IHttpConnectionFeature>()?.RemoteIpAddress?.ToString();
        var outcome = await sessions.JoinAsync(entry.UserId, sessionPin, entry.MachineName, ip, Context.ConnectionAborted);

        if (entry.LabSessionId is { } old && old != outcome.Result.Session.LabSessionId)
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, SessionService.GroupName(old));
        entry.LabSessionId = outcome.Result.Session.LabSessionId;
        entry.SessionStudentId = outcome.Seat.SessionStudentId;
        await Groups.AddToGroupAsync(Context.ConnectionId, SessionService.GroupName(outcome.Result.Session.LabSessionId));

        events.RaiseStudentJoined(outcome.Result.Session.LabSessionId, new SeatInfo(outcome.Seat.SessionStudentId, outcome.Student.StudentId,
            outcome.Student.StudentNumber, outcome.Student.DisplayName, outcome.Seat.MachineName, outcome.Seat.IpAddress));
        return outcome.Result;
    }

    public async Task Heartbeat(DateTimeOffset timestamp, int? activeProblemId)
    {
        if (connections.Get(Context.ConnectionId) is not { SessionStudentId: { } seat, LabSessionId: { } session } entry) return;
        await sessions.HeartbeatAsync(seat, Context.ConnectionAborted);
        if (entry.ActiveProblemId != activeProblemId)
        {
            entry.ActiveProblemId = activeProblemId;
            events.RaiseActiveProblemChanged(session, seat, activeProblemId);
        }
    }

    [Authorize(Roles = nameof(UserRole.Student))]
    public async Task<SubmitReceipt> Submit(SubmitRequest request)
    {
        var entry = connections.Get(Context.ConnectionId) ?? throw new HubException("Reconnect and try again.");
        if (entry.SessionStudentId is not { } seat) throw new HubException("Join the session before submitting.");
        return await submissions.SubmitAsync(entry.UserId, seat, request, Context.ConnectionAborted);
    }

    [Authorize(Roles = nameof(UserRole.Student))]
    public Task<VerdictReport?> GetSubmission(long submissionId) =>
        submissions.GetAsync(Context.User!.GetUserId(), submissionId, Context.ConnectionAborted);

    [Authorize(Roles = nameof(UserRole.Student))]
    public async Task<IReadOnlyList<SubmitReceipt>> SubmitFinal(IReadOnlyList<SubmitRequest> requests)
    {
        var entry = connections.Get(Context.ConnectionId) ?? throw new HubException("Reconnect and try again.");
        if (entry.SessionStudentId is not { } seat) throw new HubException("Join the session before submitting.");
        return await submissions.SubmitFinalAsync(entry.UserId, seat, requests, Context.ConnectionAborted);
    }

    /// <summary>FR-T-12: kept in memory for the teacher; a snapshot is stored every 30 s per problem for playback.</summary>
    [Authorize(Roles = nameof(UserRole.Student))]
    public async Task CodeChanged(CodeUpdate update)
    {
        if (update is null || update.SourceCode is null || update.SourceCode.Length > SubmissionLimits.MaxSourceChars) return;
        if (connections.Get(Context.ConnectionId) is not { SessionStudentId: { } seat, LabSessionId: { } session }) return;
        if (!await IsActivityProblemAsync(session, update.ProblemId)) return;
        var now = Now;
        if (!live.UpdateCode(session, seat, new LiveCode(update.ProblemId, update.Language, update.SourceCode, now), out var snapshotDue)) return;
        if (snapshotDue)
        {
            await using var db = await dbFactory.CreateDbContextAsync(Context.ConnectionAborted);
            db.CodeSnapshots.Add(new CodeSnapshot
            {
                SessionStudentId = seat, ProblemId = update.ProblemId, LanguageId = update.Language, CapturedAt = now, SourceCode = update.SourceCode,
            });
            await db.SaveChangesAsync(Context.ConnectionAborted);
        }
        events.RaiseCodeUpdated(session, seat);
    }

    [Authorize(Roles = nameof(UserRole.Student))]
    public async Task RunCompleted(RunMirror run)
    {
        if (run is null || connections.Get(Context.ConnectionId) is not { SessionStudentId: { } seat, LabSessionId: { } session }) return;
        if (!await IsActivityProblemAsync(session, run.ProblemId)) return;
        live.UpdateRun(session, seat, new MirroredRun(run.ProblemId, run.Language, Clip(run.Summary, 200) ?? "",
            Math.Max(0, run.Passed), Math.Max(0, run.Total), Clip(run.Output, SubmissionLimits.MaxMirroredOutput), Now));
        events.RaiseRunMirrored(session, seat);
    }

    /// <summary>FR-T-15: stored and shown in HASA Console's feed. Repeats of the same kind within a few seconds are dropped.</summary>
    [Authorize(Roles = nameof(UserRole.Student))]
    public async Task ReportViolation(ViolationType type, string? details)
    {
        if (!Enum.IsDefined(type) || connections.Get(Context.ConnectionId) is not { SessionStudentId: { } seat, LabSessionId: { } session }) return;
        var now = Now;
        if (!live.AllowViolation(session, seat, type, now)) return;
        await using var db = await dbFactory.CreateDbContextAsync(Context.ConnectionAborted);
        var violation = new Violation { SessionStudentId = seat, OccurredAt = now, Type = type, Details = Clip(details, 500) };
        db.Violations.Add(violation);
        await db.SaveChangesAsync(Context.ConnectionAborted);
        var name = await db.SessionStudents.Where(s => s.SessionStudentId == seat).Select(s => s.Student.DisplayName).SingleAsync(Context.ConnectionAborted);
        events.RaiseViolation(new ViolationInfo(session, seat, name, type, violation.Details, now));
    }

    /// <summary>§9: shown on the student's tile, so the teacher sees PCs that aren't locked down.</summary>
    [Authorize(Roles = nameof(UserRole.Student))]
    public Task LockdownChanged(LockdownStatus status)
    {
        if (status is null || !Enum.IsDefined(status.State) || connections.Get(Context.ConnectionId) is not { } entry) return Task.CompletedTask;
        entry.Lockdown = status with { Detail = Clip(status.Detail, 200) };
        if (entry is { LabSessionId: { } session, SessionStudentId: { } seat }) events.RaiseLockdownChanged(session, seat);
        return Task.CompletedTask;
    }

    /// <summary>Only problems of the session's activity are recorded (the database checks the rest).</summary>
    private async Task<bool> IsActivityProblemAsync(int labSessionId, int problemId)
    {
        if (live.ActivityProblems(labSessionId) is not { } ids)
        {
            await using var db = await dbFactory.CreateDbContextAsync(Context.ConnectionAborted);
            ids = (await db.LabSessions.Where(s => s.LabSessionId == labSessionId)
                .SelectMany(s => s.Activity.Problems.Select(p => p.ProblemId)).ToListAsync(Context.ConnectionAborted)).ToHashSet();
            live.SetActivityProblems(labSessionId, ids);
        }
        return ids.Contains(problemId);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private string? MachineName => connections.Get(Context.ConnectionId)?.MachineName;

    private static string? Clip(string? text, int max) => text is null ? null : text.Length <= max ? text : text[..max];
}
