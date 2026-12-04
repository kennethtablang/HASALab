namespace HasaLab.Hub;

/// <summary>Settings of the embedded HASA Hub (§11, §12.8). Defaults match the spec's ports and rules.</summary>
public sealed class HubOptions
{
    /// <summary>Shown to students when they discover the Hub (e.g. "Computer Lab 2").</summary>
    public string LabName { get; set; } = "HASA Lab";

    /// <summary>Where Kestrel listens. <c>0.0.0.0</c> = every network card, so student PCs on the LAN can connect.</summary>
    public string Urls { get; set; } = $"http://0.0.0.0:{Protocol.LabHubRoutes.HttpPort}";

    public string ConnectionString { get; set; } = Data.HasaLabDbContext.DefaultConnectionString;

    /// <summary>Answer UDP discovery broadcasts (§15). Off in tests.</summary>
    public bool EnableDiscovery { get; set; } = true;

    public int DiscoveryPort { get; set; } = Protocol.HubDiscovery.Port;

    /// <summary>The port announced in discovery replies (the HTTP port student PCs connect to).</summary>
    public int AdvertisedPort { get; set; } = Protocol.LabHubRoutes.HttpPort;

    /// <summary>§3.3: tokens expire after 8 hours.</summary>
    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromHours(8);

    /// <summary>§3.3: 5 failed attempts → 5-minute lockout.</summary>
    public int MaxFailedLogins { get; set; } = 5;

    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Official judging: worker count, sandbox folder, output cap (§13.6).</summary>
    public Judge.JudgeOptions Judge { get; set; } = new();

    /// <summary>The built-in compilers; null finds them via HASA_TOOLCHAINS or a toolchains.json next to the app (§4.1).</summary>
    public string? ToolchainsPath { get; set; }

    public const string Issuer = "HasaHub";
    public const string Audience = "HasaLab";
}
