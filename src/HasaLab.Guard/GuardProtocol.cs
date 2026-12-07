using System.Text.Json;
using System.Text.Json.Serialization;
using HasaLab.Core.Enums;

namespace HasaLab.Guard;

/// <summary>
/// HASA Student ↔ HASA Guard over a local named pipe (§9): one JSON object per line. Only HASA Student itself may
/// connect (the Guard checks the client process's path), and the Guard works for the Windows user on the other end.
/// </summary>
public static class GuardProtocol
{
    public const string PipeName = "HasaLab.Guard.v1";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Write<T>(T message) => JsonSerializer.Serialize(message, Json);

    public static T? Read<T>(string? line) where T : class
    {
        if (string.IsNullOrWhiteSpace(line) || line.Length > 64 * 1024) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(line, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>What a session's lockdown includes (§9.1). Layers 3 and 4 are always on; the rest follow the activity.</summary>
/// <param name="StrictExplorer">Layer 6: Explorer (desktop, Start, taskbar) closed for the session (activity "strict lockdown").</param>
/// <param name="BlockUsbStorage">Layer 7: USB flash drives off for the session.</param>
public sealed record GuardPolicy(bool StrictExplorer = false, bool BlockUsbStorage = false);

public enum GuardRequestKind
{
    /// <summary>A session started: lock down with <see cref="GuardRequest.Policy"/>.</summary>
    Engage,

    /// <summary>The session ended (or the student left it): release everything.</summary>
    Release,

    /// <summary>HASA Hub answered just now (§9.3 fail-safe 2: no answer for 3 minutes releases the lockdown).</summary>
    HubAlive,

    /// <summary>The teacher's offline unlock code was typed (§9.3 fail-safe 3).</summary>
    Unlock,

    Status,

    /// <summary>
    /// §18.3: install the HASA Student update published at <see cref="GuardRequest.Feed"/> (an http(s) feed). The Guard
    /// checks the publisher's signature, version and SHA-256 itself, answers <see cref="GuardEventKind.UpdateReady"/>,
    /// waits for HASA Student to close, replaces its files and starts it again for the same user.
    /// </summary>
    InstallUpdate,
}

public sealed record GuardRequest(GuardRequestKind Kind, GuardPolicy? Policy = null, string? Code = null, string? Reason = null, string? Feed = null);

/// <summary>
/// <c>Update*</c>: progress of <see cref="GuardRequestKind.InstallUpdate"/>; <c>UpdateReady</c> means "close HASA Student now";
/// <c>UpdateFailed</c> and <c>UpdateUpToDate</c> (nothing newer on the feed) end the request.
/// </summary>
public enum GuardEventKind { Status, Violation, Released, Error, UpdateProgress, UpdateReady, UpdateFailed, UpdateUpToDate }

/// <param name="RestartExplorer">After a strict lockdown: HASA Student starts Explorer again for the user.</param>
public sealed record GuardEvent(GuardEventKind Kind, bool Engaged = false, string? Message = null, ViolationType? Violation = null,
    string? Details = null, bool RestartExplorer = false);
