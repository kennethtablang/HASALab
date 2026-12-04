using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using HasaLab.Data;
using HasaLab.Protocol;

namespace HasaLab.Teacher.Services;

/// <summary>
/// HASA Console's settings on the teacher PC (§18.1), in <c>%LOCALAPPDATA%\HasaLab\console.json</c>. Environment
/// variables override them for testing: <c>HASA_DB</c> (database), <c>HASA_HUB_URLS</c> (where the Hub listens, e.g.
/// <c>http://127.0.0.1:5099</c>) and <c>HASA_HUB_DISCOVERY=0</c> (no UDP discovery).
/// </summary>
public sealed class ConsoleSettings
{
    public static readonly string DefaultPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "console.json");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Null = <c>HASA_DB</c>, else SQL Server Express on this PC.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Shown to students when they find the Hub (e.g. "Computer Lab 2").</summary>
    public string? LabName { get; set; }

    public int HubPort { get; set; } = LabHubRoutes.HttpPort;

    [JsonIgnore] public string? FilePath { get; private set; }

    public string EffectiveConnectionString =>
        Environment.GetEnvironmentVariable(HasaLabDatabase.ConnectionStringVariable) is { Length: > 0 } fromEnv ? fromEnv
        : ConnectionString is { Length: > 0 } saved ? saved
        : HasaLabDbContext.DefaultConnectionString;

    /// <summary>True when HASA_DB decides the database, so the setting can't be changed from the Console.</summary>
    public static bool DatabaseFromEnvironment => Environment.GetEnvironmentVariable(HasaLabDatabase.ConnectionStringVariable) is { Length: > 0 };

    public string HubUrls => Environment.GetEnvironmentVariable("HASA_HUB_URLS") is { Length: > 0 } urls ? urls : $"http://0.0.0.0:{HubPort}";

    public bool EnableDiscovery => Environment.GetEnvironmentVariable("HASA_HUB_DISCOVERY") != "0";

    public string EffectiveLabName => LabName is { Length: > 0 } name ? name : Environment.MachineName;

    public static ConsoleSettings Load(string? path = null)
    {
        path ??= DefaultPath;
        ConsoleSettings settings;
        try
        {
            settings = File.Exists(path) ? JsonSerializer.Deserialize<ConsoleSettings>(File.ReadAllText(path), Json) ?? new() : new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            settings = new();
        }
        settings.FilePath = path;
        return settings;
    }

    public void Save()
    {
        var path = FilePath ?? DefaultPath;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }
}
