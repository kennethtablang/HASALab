using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace HasaLab.Hub.Sessions;

/// <summary>
/// Hub → Teacher (§15.3): in-process events HASA Console subscribes to. Raised on Hub threads; the Console
/// marshals to its UI thread.
/// </summary>
public sealed class LabEvents
{
    public event Action<int, int>? RegistrationPending;             // teacherId, userId
    public event Action<int, SeatInfo>? StudentJoined;              // labSessionId, seat
    public event Action<int, int>? StudentDisconnected;             // labSessionId, sessionStudentId
    public event Action<int, int, int?>? ActiveProblemChanged;      // labSessionId, sessionStudentId, problemId
    public event Action<Judging.JudgedInfo>? SubmissionJudged;
    public event Action<int, int>? CodeUpdated;                     // labSessionId, sessionStudentId (FR-T-12)
    public event Action<int, int>? RunMirrored;                     // labSessionId, sessionStudentId (FR-T-12)
    public event Action<ViolationInfo>? ViolationRaised;            // FR-T-15
    public event Action<int>? TimerChanged;                         // labSessionId: paused, resumed, extended or time up
    public event Action<int, int>? LockdownChanged;                 // labSessionId, sessionStudentId (§9)
    public event Action<int>? SessionEnded;                         // labSessionId (HASA Mentor evaluates after it, §13.7.3)
    public event Action<int>? ClarificationRequested;               // teacherId (FR-T-35)
    public event Action<int>? WorkReturned;                         // labSessionId (§13.8)

    internal void RaiseRegistrationPending(int teacherId, int userId) => RegistrationPending?.Invoke(teacherId, userId);
    internal void RaiseStudentJoined(int labSessionId, SeatInfo seat) => StudentJoined?.Invoke(labSessionId, seat);
    internal void RaiseStudentDisconnected(int labSessionId, int sessionStudentId) => StudentDisconnected?.Invoke(labSessionId, sessionStudentId);
    internal void RaiseActiveProblemChanged(int labSessionId, int sessionStudentId, int? problemId) => ActiveProblemChanged?.Invoke(labSessionId, sessionStudentId, problemId);
    internal void RaiseClarificationRequested(int teacherId) => ClarificationRequested?.Invoke(teacherId);
    internal void RaiseWorkReturned(int labSessionId) => WorkReturned?.Invoke(labSessionId);
    internal void RaiseSubmissionJudged(Judging.JudgedInfo info) => SubmissionJudged?.Invoke(info);
    internal void RaiseCodeUpdated(int labSessionId, int sessionStudentId) => CodeUpdated?.Invoke(labSessionId, sessionStudentId);
    internal void RaiseRunMirrored(int labSessionId, int sessionStudentId) => RunMirrored?.Invoke(labSessionId, sessionStudentId);
    internal void RaiseViolation(ViolationInfo info) => ViolationRaised?.Invoke(info);
    internal void RaiseTimerChanged(int labSessionId) => TimerChanged?.Invoke(labSessionId);
    internal void RaiseLockdownChanged(int labSessionId, int sessionStudentId) => LockdownChanged?.Invoke(labSessionId, sessionStudentId);
    internal void RaiseSessionEnded(int labSessionId) => SessionEnded?.Invoke(labSessionId);
}

/// <summary>A policy violation reported by a student PC (FR-T-15).</summary>
public sealed record ViolationInfo(int LabSessionId, int SessionStudentId, string StudentName, Core.Enums.ViolationType Type, string? Details, DateTime OccurredAt);

public sealed record SeatInfo(int SessionStudentId, int StudentId, string StudentNumber, string StudentName, string? MachineName, string? IpAddress);

/// <summary>
/// Who is connected (single active login, §3.3): one SignalR connection per account. When the same account connects
/// from a second PC, the first one is told why and disconnected.
/// </summary>
public sealed class ConnectionRegistry
{
    public sealed record Entry(string ConnectionId, int UserId, HubCallerContext Context)
    {
        public string? MachineName { get; set; }
        public string? AppVersion { get; set; }
        public int? LabSessionId { get; set; }
        public int? SessionStudentId { get; set; }
        /// <summary>The problem open on the student's screen (from heartbeats), for HASA Console's tiles.</summary>
        public int? ActiveProblemId { get; set; }

        /// <summary>Whether the PC is locked down (§9), as HASA Student last reported.</summary>
        public Protocol.LockdownStatus? Lockdown { get; set; }
    }

    private readonly ConcurrentDictionary<int, Entry> _byUser = new();
    private readonly ConcurrentDictionary<string, Entry> _byConnection = new();

    /// <summary>Adds the connection and returns the one it replaces, if any.</summary>
    public Entry? Add(int userId, HubCallerContext context)
    {
        var entry = new Entry(context.ConnectionId, userId, context);
        _byConnection[context.ConnectionId] = entry;
        Entry? previous = null;
        _byUser.AddOrUpdate(userId, entry, (_, old) => { previous = old; return entry; });
        return previous is not null && previous.ConnectionId != context.ConnectionId ? previous : null;
    }

    public Entry? Remove(string connectionId)
    {
        if (!_byConnection.TryRemove(connectionId, out var entry)) return null;
        _byUser.TryRemove(new KeyValuePair<int, Entry>(entry.UserId, entry));
        return entry;
    }

    public Entry? Get(string connectionId) => _byConnection.GetValueOrDefault(connectionId);

    public bool IsOnline(int userId) => _byUser.ContainsKey(userId);

    public Entry? FindByUser(int userId) => _byUser.GetValueOrDefault(userId);

    /// <summary>The connection sitting in this session seat, if the student is online.</summary>
    public Entry? FindBySeat(int sessionStudentId) => _byUser.Values.FirstOrDefault(e => e.SessionStudentId == sessionStudentId);

    public int Count => _byConnection.Count;

    public IReadOnlyList<Entry> All => [.. _byConnection.Values];
}
