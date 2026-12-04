using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HasaLab.Mentor;

namespace HasaLab.Student.Services;

/// <summary>
/// HASA Student settings. Two layers, the second overriding the first:
/// <list type="number">
/// <item><c>hasa-student.json</c> next to <c>HasaStudent.exe</c>: lab-wide defaults the instructor deploys
/// (update source, AI endpoint).</item>
/// <item><c>%LOCALAPPDATA%\HasaLab\student-settings.json</c>: this Windows account's own changes.</item>
/// </list>
/// No secrets live here; the cloud AI key stays in the Anthropic SDK's own credential store.
/// </summary>
public enum LockdownMode { Auto, On, Off }

public sealed record StudentSettings
{
    /// <summary>Where updates are published: an http(s) URL or a folder/UNC path holding <c>manifest.json</c>.</summary>
    public string? UpdateFeed { get; init; }
    public bool AutoCheckForUpdates { get; init; } = true;
    public double UpdateCheckIntervalHours { get; init; } = 4;
    public MentorSettings Mentor { get; init; } = new();

    /// <summary>
    /// HASA Hub's address (<c>teacher-pc</c>, <c>192.168.1.10:5080</c>…). Empty or <c>"auto"</c> finds it with a LAN
    /// broadcast (FR-S-01); a lab whose network blocks broadcasts sets it in the lab-wide file.
    /// </summary>
    public string? HubAddress { get; init; }

    public static readonly string MachineFile = Path.Combine(AppContext.BaseDirectory, "hasa-student.json");
    public static readonly string UserFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "student-settings.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static StudentSettings Load()
    {
        var merged = new JsonObject();
        foreach (var file in new[] { MachineFile, UserFile })
            if (ReadObject(file) is { } layer) Merge(merged, layer);
        try
        {
            return merged.Deserialize<StudentSettings>(Json) ?? new StudentSettings();
        }
        catch (JsonException)
        {
            return new StudentSettings();
        }
    }

    /// <summary>
    /// Update publisher keys trusted by this PC: <c>"updatePublicKeys"</c> in the lab-wide file only. The per-user
    /// file can't add keys, so a student who changes the update source still can't make the app install their own build.
    /// </summary>
    public static IReadOnlyList<string> MachineUpdatePublicKeys()
    {
        if (ReadObject(MachineFile)?["updatePublicKeys"] is not JsonArray keys) return [];
        return [.. keys.Select(k => k?.GetValueKind() == JsonValueKind.String ? k.GetValue<string>() : null)
                       .Where(k => !string.IsNullOrWhiteSpace(k))!];
    }

    /// <summary>
    /// §9 lockdown, from the lab-wide file only (a student can't turn it off in their own settings):
    /// <c>"lockdown": "auto"</c> (default: locked down when HASA Guard is installed), <c>"on"</c> (also the kiosk
    /// window and keyboard hook when HASA Guard isn't running) or <c>"off"</c>; <c>"blockUsbStorage": true</c> turns
    /// USB flash drives off during sessions.
    /// </summary>
    public static (LockdownMode Mode, bool BlockUsbStorage) MachineLockdown()
    {
        var machine = ReadObject(MachineFile);
        var text = machine?["lockdown"] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;
        var mode = text?.Trim().ToLowerInvariant() switch { "on" => LockdownMode.On, "off" => LockdownMode.Off, _ => LockdownMode.Auto };
        var usb = machine?["blockUsbStorage"] is JsonValue u && u.GetValueKind() == JsonValueKind.True;
        return (mode, usb);
    }

    /// <summary>Saves one per-user change (e.g. <c>"updateFeed"</c>) without copying the lab-wide values.</summary>
    public static void SaveUserValue(string property, JsonNode? value)
    {
        var user = ReadObject(UserFile) ?? new JsonObject();
        user[property] = value;
        Directory.CreateDirectory(Path.GetDirectoryName(UserFile)!);
        File.WriteAllText(UserFile, user.ToJsonString(Json));
    }

    private static JsonObject? ReadObject(string path)
    {
        try
        {
            return File.Exists(path)
                ? JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                }) as JsonObject
                : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void Merge(JsonObject target, JsonObject source)
    {
        foreach (var (key, value) in source)
        {
            if (value is JsonObject child && target[key] is JsonObject existing) Merge(existing, child);
            else target[key] = value?.DeepClone();
        }
    }
}
