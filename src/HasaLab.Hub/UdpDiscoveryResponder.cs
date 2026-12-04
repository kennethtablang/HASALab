using System.Net;
using System.Net.Sockets;
using System.Text;
using HasaLab.Protocol;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HasaLab.Hub;

/// <summary>
/// Answers <c>HASA_DISCOVER v1</c> broadcasts on UDP 5081 with <c>HASA_HUB {ip}:5080 {labName}</c> (§15). The IP is
/// the teacher PC's address on the network the request came from, so it works on PCs with several network cards.
/// </summary>
public sealed class UdpDiscoveryResponder(IOptions<HubOptions> options, ILogger<UdpDiscoveryResponder> log) : BackgroundService
{
    /// <summary>The port actually bound (useful when configured as 0 in tests).</summary>
    public int? BoundPort { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        try
        {
            udp.Client.Bind(new IPEndPoint(IPAddress.Any, options.Value.DiscoveryPort));
        }
        catch (SocketException e)
        {
            log.LogWarning(e, "UDP discovery is off: port {Port} is in use. Students can still enter this PC's address.", options.Value.DiscoveryPort);
            return;
        }
        BoundPort = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
        log.LogInformation("Answering HASA discovery on UDP {Port}", BoundPort);

        while (!stoppingToken.IsCancellationRequested)
        {
            UdpReceiveResult request;
            try
            {
                request = await udp.ReceiveAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                continue;   // e.g. ICMP "port unreachable" from an earlier reply
            }

            if (Encoding.UTF8.GetString(request.Buffer).Trim() != HubDiscovery.Request) continue;
            var host = LocalAddressFor(request.RemoteEndPoint.Address);
            var reply = Encoding.UTF8.GetBytes(HubDiscovery.FormatReply(host, options.Value.AdvertisedPort, options.Value.LabName));
            try
            {
                await udp.SendAsync(reply, request.RemoteEndPoint, stoppingToken);
            }
            catch (SocketException e)
            {
                log.LogDebug(e, "Discovery reply to {Remote} failed", request.RemoteEndPoint);
            }
        }
    }

    /// <summary>Which of this PC's addresses the student's PC can reach: the one Windows would route to it from.</summary>
    internal static string LocalAddressFor(IPAddress remote)
    {
        if (IPAddress.IsLoopback(remote)) return IPAddress.Loopback.ToString();
        try
        {
            using var probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            probe.Connect(remote, 9);   // no packet is sent; this only picks the route
            return ((IPEndPoint)probe.LocalEndPoint!).Address.ToString();
        }
        catch (SocketException)
        {
            return Dns.GetHostName();
        }
    }
}
