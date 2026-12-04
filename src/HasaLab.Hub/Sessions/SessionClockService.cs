using HasaLab.Core.Enums;
using HasaLab.Data;
using HasaLab.Protocol;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HasaLab.Hub.Sessions;

/// <summary>
/// FR-S-14: watches the timed sessions. When one runs out of time (pauses and extensions counted), it is marked
/// <see cref="Core.Entities.LabSession.TimeUpAt"/> and every student is told to submit their last code
/// (<see cref="ILabHubClient.ForceSubmit"/>). The Hub keeps the time, so a PC with a wrong clock can't add any.
/// </summary>
public sealed class SessionClockService(
    IDbContextFactory<HasaLabDbContext> dbFactory,
    IHubContext<LabHub, ILabHubClient> hub,
    LabEvents events,
    TimeProvider clock,
    ILogger<SessionClockService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(Interval, clock, stoppingToken);
                await CheckAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;   // the Hub is stopping
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Checking session timers failed");
            }
        }
    }

    /// <summary>One pass: returns the sessions whose time just ran out.</summary>
    public async Task<IReadOnlyList<int>> CheckAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var running = await db.LabSessions
            .Where(s => s.Status == LabSessionStatus.Live && s.TimeUpAt == null && s.StartedAt != null && s.Activity.DurationMinutes != null)
            .Include(s => s.Activity)
            .ToListAsync(ct);
        var upNow = running.Where(s => SessionTime.Remaining(s.StartedAt, s.Activity.DurationMinutes, s.ExtraMinutes, s.PausedSeconds, s.PausedAt, now) == TimeSpan.Zero).ToList();
        if (upNow.Count == 0) return [];
        foreach (var session in upNow) session.TimeUpAt = now;
        await db.SaveChangesAsync(ct);
        foreach (var session in upNow)
        {
            await hub.Clients.Group(SessionService.GroupName(session.LabSessionId)).ForceSubmit(SessionService.TimeUpReason);
            events.RaiseTimerChanged(session.LabSessionId);
        }
        return [.. upNow.Select(s => s.LabSessionId)];
    }
}
