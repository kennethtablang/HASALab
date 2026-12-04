using System.Security.Cryptography;
using System.Text.Json;

namespace HasaLab.Core.Updates;

/// <summary>
/// <c>manifest.json</c> of an update feed (§18.3). HASA Console serves it at <c>http://{hub}:5080/update/</c>;
/// until the Hub exists any web server or shared folder works, e.g. <c>\\teacher-pc\HasaUpdates\</c>.
/// </summary>
/// <param name="Product">Which app the package is for, e.g. <c>HasaStudent</c>.</param>
/// <param name="Version">Release version (<c>major.minor.patch</c>).</param>
/// <param name="Package">Package file name or URL, relative to the manifest: a <c>.zip</c> of the app folder, or an <c>.exe</c>/<c>.msi</c> installer.</param>
/// <param name="Sha256">Hex SHA-256 of the package. Checked before anything is installed.</param>
/// <param name="MinimumVersion">Versions below this must update before they can join a session (optional).</param>
public sealed record UpdateManifest(
    string Product,
    string Version,
    string Package,
    string Sha256,
    long SizeBytes,
    DateTimeOffset Published,
    string? Notes = null,
    string? MinimumVersion = null)
{
    public const string FileName = "manifest.json";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public Version ParsedVersion => ParseVersion(Version);

    public bool IsNewerThan(Version current) => Normalize(ParsedVersion) > Normalize(current);

    public bool IsRequiredFor(Version current) =>
        MinimumVersion is not null && Normalize(current) < Normalize(ParseVersion(MinimumVersion));

    public static UpdateManifest Parse(string json) =>
        JsonSerializer.Deserialize<UpdateManifest>(json.TrimStart('\uFEFF'), JsonOptions) ?? throw new JsonException("Empty update manifest.");

    /// <summary>"1.2.3", "v1.2", "1.2.3-beta+abc" → 1.2.3 (pre-release tags are ignored).</summary>
    public static Version ParseVersion(string text)
    {
        var core = text.Trim().TrimStart('v', 'V').Split('-', '+')[0];
        return System.Version.TryParse(core.Contains('.') ? core : core + ".0", out var v)
            ? v
            : throw new FormatException($"\"{text}\" is not a version number.");
    }

    /// <summary>Treats missing parts as 0 so 1.2 == 1.2.0 == 1.2.0.0.</summary>
    public static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    public static async Task<string> ComputeSha256Async(string path, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).ToLowerInvariant();
    }
}
