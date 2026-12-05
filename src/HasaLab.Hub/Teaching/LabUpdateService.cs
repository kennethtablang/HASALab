using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Updates;
using HasaLab.Data;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Protocol;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

/// <summary>What the feed folder holds: the manifest's version and whether its package and signature are there.</summary>
public sealed record FeedInfo(string Version, DateTimeOffset Published, string? Notes, string Package, bool PackageFound, bool SizeMatches, bool Signed);

/// <summary>A HASA Student PC connected to the Hub, with the version it reported.</summary>
public sealed record LabPc(string Machine, string Student, string? Version, bool InSession, bool UpToDate);

public sealed record LabUpdateStatus(string? FeedFolder, FeedInfo? Feed, string? Problem, IReadOnlyList<LabPc> Pcs);

public sealed record PushResult(int Sent, int InSession, int UpToDate);

/// <summary>
/// The lab-wide update push (§18.3, Phase 12). The teacher publishes an update with <c>tools\Publish-StudentUpdate.ps1</c>
/// into a folder; HASA Hub serves that folder read-only at <c>/update/</c> and, on *Push*, tells every HASA Student PC that
/// isn't in a session. Each PC then has HASA Guard install it, which checks the publisher's signature itself: the Hub
/// is only the delivery, so nothing here needs to be trusted.
/// </summary>
public sealed class LabUpdateService(HasaLabDbContext db, ConnectionRegistry connections, IHubContext<LabHub, ILabHubClient> hub)
{
    public const string FeedFolderKey = "Updates.FeedFolder";

    public async Task<string?> FeedFolderAsync(CancellationToken ct = default) =>
        await db.AppSettings.Where(a => a.Key == FeedFolderKey).Select(a => a.Value).SingleOrDefaultAsync(ct) is { Length: > 0 } folder ? folder : null;

    public async Task SetFeedFolderAsync(string? folder, CancellationToken ct = default)
    {
        string? value = null;
        if (!string.IsNullOrWhiteSpace(folder))
        {
            value = Path.GetFullPath(folder.Trim());
            if (!Directory.Exists(value)) throw new AccountException(ErrorCodes.InvalidRequest, "That folder doesn't exist.");
        }
        var row = await db.AppSettings.SingleOrDefaultAsync(a => a.Key == FeedFolderKey, ct);
        if (row is null) db.AppSettings.Add(new AppSetting { Key = FeedFolderKey, Value = value ?? "" });
        else row.Value = value ?? "";
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// A file of the feed for <c>GET /update/{name}</c>: only <c>manifest.json</c>, its signature and plain package names
    /// (<see cref="UpdateSignature.IsSafePackageName"/>) directly in the folder, never a link. Null answers 404.
    /// </summary>
    public async Task<string?> FeedFileAsync(string name, CancellationToken ct = default)
    {
        if (await FeedFolderAsync(ct) is not { } folder) return null;
        var allowed = name is UpdateManifest.FileName || name == UpdateManifest.FileName + UpdateSignature.FileSuffix || UpdateSignature.IsSafePackageName(name);
        if (!allowed) return null;
        var path = Path.Combine(folder, name);
        if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            return null;
        var file = new FileInfo(path);
        return file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) ? file.FullName : null;
    }

    public async Task<LabUpdateStatus> StatusAsync(CancellationToken ct = default)
    {
        var folder = await FeedFolderAsync(ct);
        var (feed, problem) = folder is null ? (null, "Choose the folder you publish HASA Student updates to.") : ReadFeed(folder);
        var latest = feed is null ? null : UpdateManifest.ParseVersion(feed.Version);
        var pcs = (await OnlineStudentsAsync(ct))
            .Select(p => new LabPc(p.Entry.MachineName ?? "?", p.Name, p.Entry.AppVersion, p.InSession,
                latest is not null && p.Entry.AppVersion is { } v && IsAtLeast(v, latest)))
            .OrderBy(p => p.Machine, StringComparer.OrdinalIgnoreCase).ToList();
        return new LabUpdateStatus(folder, feed, problem, pcs);
    }

    /// <summary>Tells every connected HASA Student PC that isn't in a live or paused session (and isn't up to date) to install the update.</summary>
    public async Task<PushResult> PushAsync(CancellationToken ct = default)
    {
        if (await FeedFolderAsync(ct) is not { } folder) throw new AccountException(ErrorCodes.InvalidRequest, "Choose the update folder first.");
        var (feed, problem) = ReadFeed(folder);
        if (feed is null || problem is not null) throw new AccountException(ErrorCodes.InvalidRequest, problem ?? "There's no update in that folder.");
        var latest = UpdateManifest.ParseVersion(feed.Version);
        int sent = 0, inSession = 0, upToDate = 0;
        foreach (var pc in await OnlineStudentsAsync(ct))
        {
            if (pc.InSession) { inSession++; continue; }
            if (pc.Entry.AppVersion is { } v && IsAtLeast(v, latest)) { upToDate++; continue; }
            await hub.Clients.Client(pc.Entry.ConnectionId).UpdateAvailable(new UpdateNotice(feed.Version));
            sent++;
        }
        return new PushResult(sent, inSession, upToDate);
    }

    private static bool IsAtLeast(string reported, Version latest)
    {
        try
        {
            return UpdateManifest.Normalize(UpdateManifest.ParseVersion(reported)) >= UpdateManifest.Normalize(latest);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private sealed record Online(ConnectionRegistry.Entry Entry, string Name, bool InSession);

    private async Task<List<Online>> OnlineStudentsAsync(CancellationToken ct)
    {
        var entries = connections.All;
        var userIds = entries.Select(e => e.UserId).Distinct().ToList();
        var students = await db.Students.Where(s => s.UserId != null && userIds.Contains(s.UserId.Value))
            .Select(s => new { UserId = s.UserId!.Value, Name = s.LastName + ", " + s.FirstName }).ToListAsync(ct);
        var names = students.GroupBy(s => s.UserId).ToDictionary(g => g.Key, g => g.First().Name);
        var sessionIds = entries.Where(e => e.LabSessionId is not null).Select(e => e.LabSessionId!.Value).Distinct().ToList();
        var live = await db.LabSessions.Where(s => sessionIds.Contains(s.LabSessionId) && (s.Status == LabSessionStatus.Live || s.Status == LabSessionStatus.Paused))
            .Select(s => s.LabSessionId).ToListAsync(ct);
        return [.. entries.Where(e => names.ContainsKey(e.UserId))
            .Select(e => new Online(e, names[e.UserId], e.LabSessionId is { } id && live.Contains(id)))];
    }

    /// <summary>The manifest in the folder, and what's wrong with the folder if anything.</summary>
    private static (FeedInfo? Feed, string? Problem) ReadFeed(string folder)
    {
        var manifestPath = Path.Combine(folder, UpdateManifest.FileName);
        if (!File.Exists(manifestPath)) return (null, "There's no update in that folder yet (no manifest.json). Publish one with tools\\Publish-StudentUpdate.ps1.");
        UpdateManifest manifest;
        try
        {
            manifest = UpdateManifest.Parse(File.ReadAllText(manifestPath));
            _ = manifest.ParsedVersion;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or FormatException or IOException)
        {
            return (null, "The folder's manifest.json is damaged. Publish the update again.");
        }
        var signed = File.Exists(manifestPath + UpdateSignature.FileSuffix);
        var package = UpdateSignature.IsSafePackageName(manifest.Package) ? new FileInfo(Path.Combine(folder, manifest.Package)) : null;
        var info = new FeedInfo(manifest.Version, manifest.Published, manifest.Notes, manifest.Package, package?.Exists == true,
            package is { Exists: true } && package.Length == manifest.SizeBytes, signed);
        var problem = !string.Equals(manifest.Product, "HasaStudent", StringComparison.OrdinalIgnoreCase) ? $"That update is for {manifest.Product}, not HASA Student."
            : !signed ? "The update isn't signed (no manifest.json.sig), so student PCs will refuse it. Publish it with tools\\Publish-StudentUpdate.ps1."
            : !info.PackageFound ? $"The package {manifest.Package} is missing from the folder."
            : !info.SizeMatches ? $"{manifest.Package} isn't the size the manifest says; publish the update again."
            : null;
        return (info, problem);
    }
}
