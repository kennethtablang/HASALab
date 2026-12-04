using HasaLab.Core.Enums;
using HasaLab.Protocol;

namespace HasaLab.Hub.Sessions;

/// <summary>
/// The session clock (FR-S-14, FR-T-16): the activity's time limit plus the teacher's extensions, with paused time not
/// counted. While a pause is running the clock stands still at the moment it began.
/// </summary>
public static class SessionTime
{
    public static TimeSpan Elapsed(DateTime? startedAt, int pausedSeconds, DateTime? pausedAt, DateTime utcNow)
    {
        if (startedAt is not { } started) return TimeSpan.Zero;
        var elapsed = (pausedAt ?? utcNow) - started - TimeSpan.FromSeconds(pausedSeconds);
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Time left, never negative; null for an untimed activity.</summary>
    public static TimeSpan? Remaining(DateTime? startedAt, int? durationMinutes, int extraMinutes, int pausedSeconds, DateTime? pausedAt, DateTime utcNow)
    {
        if (startedAt is null || durationMinutes is not { } minutes) return null;
        var left = TimeSpan.FromMinutes(minutes + extraMinutes) - Elapsed(startedAt, pausedSeconds, pausedAt, utcNow);
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    public static SessionTimer Timer(DateTime? startedAt, int? durationMinutes, int extraMinutes, int pausedSeconds, DateTime? pausedAt,
        LabSessionStatus status, DateTime utcNow) =>
        new(Remaining(startedAt, durationMinutes, extraMinutes, pausedSeconds, pausedAt, utcNow) is { } left ? (int)Math.Ceiling(left.TotalSeconds) : null,
            status == LabSessionStatus.Paused);
}
