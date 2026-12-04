using System.Net;
using System.Net.Sockets;
using System.Text;

namespace HasaLab.Protocol;

/// <summary>A Hub that answered discovery: where to connect and what the lab is called.</summary>
public sealed record DiscoveredHub(string Host, int Port, string LabName)
{
    public Uri BaseAddress => new($"http://{Host}:{Port}/");
}

/// <summary>
/// Zero-configuration Hub discovery (§11.1, §15): the student broadcasts <c>HASA_DISCOVER v1</c> on UDP 5081 and the
/// Hub replies <c>HASA_HUB {ip}:5080 {labName}</c>. A manual address is the fallback (FR-S-01).
/// </summary>
public static class HubDiscovery
{
    public const int Port = 5081;
    public const string Request = "HASA_DISCOVER v1";
    public const string ReplyPrefix = "HASA_HUB ";

    public static string FormatReply(string host, int port, string labName) =>
        $"{ReplyPrefix}{host}:{port} {labName.ReplaceLineEndings(" ").Trim()}";

    public static DiscoveredHub? ParseReply(string text)
    {
        if (!text.StartsWith(ReplyPrefix, StringComparison.Ordinal)) return null;
        var rest = text[ReplyPrefix.Length..];
        var space = rest.IndexOf(' ');
        var endpoint = space < 0 ? rest : rest[..space];
        var labName = space < 0 ? "" : rest[(space + 1)..].Trim();
        var colon = endpoint.LastIndexOf(':');
        if (colon <= 0 || !int.TryParse(endpoint[(colon + 1)..], out var port) || port is < 1 or > 65535) return null;
        return new DiscoveredHub(endpoint[..colon], port, labName);
    }

    /// <summary>
    /// Broadcasts a discovery request and collects replies until <paramref name="timeout"/>. Several Hubs can answer
    /// (two labs on one network); the caller lets the student pick.
    /// </summary>
    public static async Task<IReadOnlyList<DiscoveredHub>> FindAsync(TimeSpan timeout, int port = Port, IPAddress? target = null, CancellationToken ct = default)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        var request = Encoding.UTF8.GetBytes(Request);
        await udp.SendAsync(request, new IPEndPoint(target ?? IPAddress.Broadcast, port), ct);

        var found = new List<DiscoveredHub>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        try
        {
            while (true)
            {
                var reply = await udp.ReceiveAsync(deadline.Token);
                if (ParseReply(Encoding.UTF8.GetString(reply.Buffer)) is { } hub && !found.Contains(hub)) found.Add(hub);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
        return found;
    }
}
