using System.Collections.Concurrent;
using HasaLab.Core.Enums;

namespace HasaLab.Hub.Sessions;

/// <summary>The code on a student's screen (FR-T-12), as last reported.</summary>
public sealed record LiveCode(int ProblemId, LanguageId Language, string Code, DateTime UpdatedAt);

/// <summary>A local Run mirrored to the teacher (FR-T-12).</summary>
public sealed record MirroredRun(int ProblemId, LanguageId Language, string Summary, int Passed, int Total, string? Output, DateTime At);

/// <summary>Whether a screen is locked, and the message on it.</summary>
public sealed record ScreenState(bool Locked, string? Message);

/// <summary>
/// What HASA Hub keeps in memory about live sessions and isn't worth a database row per change: each seat's current
/// code and last Run (for the live view and Focus Wall), screen locks (so a PC that reconnects stays locked), and the
/// throttle that keeps repeated violation reports from flooding the feed. Lost on restart, which only costs the live view
/// until the next keystroke.
/// </summary>
public sealed class LiveSessionState
{
    /// <summary>A code snapshot is stored for playback at most this often per problem (§14.2 CodeSnapshot).</summary>
    public static readonly TimeSpan SnapshotInterval = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan MinViolationInterval = TimeSpan.FromSeconds(5);

    private sealed class Seat(int labSessionId)
    {
        public int LabSessionId { get; } = labSessionId;
        public LiveCode? Code;
        public MirroredRun? Run;
        public ScreenState? Screen;   // null = follow the session-wide state
        public readonly Dictionary<(int, LanguageId), (DateTime At, string Code)> Snapshots = [];
        public readonly Dictionary<ViolationType, DateTime> LastViolation = [];
    }

    private readonly ConcurrentDictionary<int, Seat> _seats = new();
    private readonly ConcurrentDictionary<int, ScreenState> _sessionScreens = new();
    private readonly ConcurrentDictionary<int, IReadOnlySet<int>> _activityProblems = new();

    private Seat For(int labSessionId, int seatId) => _seats.GetOrAdd(seatId, _ => new Seat(labSessionId));

    // ── Live code and runs ────────────────────────────────────────────────────

    /// <summary>
    /// Records the student's code. Returns false when nothing changed, and sets <paramref name="snapshotDue"/> when it
    /// should also be stored for playback.
    /// </summary>
    public bool UpdateCode(int labSessionId, int seatId, LiveCode code, out bool snapshotDue)
    {
        snapshotDue = false;
        var seat = For(labSessionId, seatId);
        lock (seat)
        {
            if (seat.Code is { } last)
            {
                if (last.ProblemId == code.ProblemId && last.Language == code.Language && last.Code == code.Code) return false;
            }
            seat.Code = code;
            var key = (code.ProblemId, code.Language);
            if (!seat.Snapshots.TryGetValue(key, out var snap) || (code.UpdatedAt - snap.At >= SnapshotInterval && snap.Code != code.Code))
            {
                seat.Snapshots[key] = (code.UpdatedAt, code.Code);
                snapshotDue = true;
            }
            return true;
        }
    }

    public void UpdateRun(int labSessionId, int seatId, MirroredRun run)
    {
        var seat = For(labSessionId, seatId);
        lock (seat) seat.Run = run;
    }

    public (LiveCode? Code, MirroredRun? Run) Live(int seatId)
    {
        if (!_seats.TryGetValue(seatId, out var seat)) return (null, null);
        lock (seat) return (seat.Code, seat.Run);
    }

    /// <summary>Allows one report per violation type per seat every few seconds.</summary>
    public bool AllowViolation(int labSessionId, int seatId, ViolationType type, DateTime now)
    {
        var seat = For(labSessionId, seatId);
        lock (seat)
        {
            if (seat.LastViolation.TryGetValue(type, out var last) && now - last < MinViolationInterval) return false;
            seat.LastViolation[type] = now;
            return true;
        }
    }

    // ── Screen locks ─────────────────────────────────────────────────────────

    public void LockAll(int labSessionId, string? message)
    {
        _sessionScreens[labSessionId] = new ScreenState(true, message);
        ClearSeatScreens(labSessionId);
    }

    public void UnlockAll(int labSessionId)
    {
        _sessionScreens.TryRemove(labSessionId, out _);
        ClearSeatScreens(labSessionId);
    }

    public void SetSeatScreen(int labSessionId, int seatId, ScreenState state)
    {
        var seat = For(labSessionId, seatId);
        lock (seat) seat.Screen = state;
    }

    /// <summary>The seat's own lock if the teacher set one, otherwise the session's.</summary>
    public ScreenState ScreenOf(int labSessionId, int seatId)
    {
        if (_seats.TryGetValue(seatId, out var seat))
            lock (seat)
                if (seat.Screen is { } own) return own;
        return _sessionScreens.GetValueOrDefault(labSessionId) ?? new ScreenState(false, null);
    }

    private void ClearSeatScreens(int labSessionId)
    {
        foreach (var seat in _seats.Values.Where(s => s.LabSessionId == labSessionId))
            lock (seat) seat.Screen = null;
    }

    // ── Activity problems (to check what students report) ──────────────────────

    public IReadOnlySet<int>? ActivityProblems(int labSessionId) => _activityProblems.GetValueOrDefault(labSessionId);

    public void SetActivityProblems(int labSessionId, IReadOnlySet<int> problemIds) => _activityProblems[labSessionId] = problemIds;

    /// <summary>The session ended: forget its seats.</summary>
    public void EndSession(int labSessionId)
    {
        _sessionScreens.TryRemove(labSessionId, out _);
        _activityProblems.TryRemove(labSessionId, out _);
        foreach (var (id, seat) in _seats.Where(p => p.Value.LabSessionId == labSessionId).ToList())
            _seats.TryRemove(new KeyValuePair<int, Seat>(id, seat));
    }
}
