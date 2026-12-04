using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace HasaLab.Hub;

/// <summary>
/// Logs hub method failures that are real errors. A <see cref="HubException"/> is a deliberate, student-safe refusal
/// (wrong PIN, not in the section), so it isn't logged; SignalR's own dispatcher log, which can't tell the two
/// apart, is turned off in <see cref="HasaHubHost"/>.
/// </summary>
internal sealed class HubErrorLogFilter(ILogger<LabHub> logger) : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocation, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(invocation);
        }
        catch (Exception e) when (e is not HubException and not OperationCanceledException)
        {
            logger.LogError(e, "Hub method {Method} failed for connection {ConnectionId}.", invocation.HubMethodName, invocation.Context.ConnectionId);
            throw;
        }
    }
}
