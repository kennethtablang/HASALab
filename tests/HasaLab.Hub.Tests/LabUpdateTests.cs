using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Updates;
using HasaLab.Hub.Accounts;
using HasaLab.Hub.Sessions;
using HasaLab.Hub.Teaching;
using HasaLab.Protocol;
using HasaLab.Student.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Tests;

/// <summary>The lab's update feed folder is one setting for the whole Hub, so these tests don't run side by side.</summary>
[CollectionDefinition(Name)]
public sealed class UpdateFeedCollection
{
    public const string Name = "Update feed";
}

/// <summary>Phase 12 (§18.3): HASA Hub serves the publisher's feed read-only and pushes updates to PCs not in a session.</summary>
[Collection(UpdateFeedCollection.Name)]
public class LabUpdateTests(HubFixture hub) : IAsyncLifetime
{
    private readonly string _feed = Path.Combine(Path.GetTempPath(), "HasaHubFeedTests", Guid.NewGuid().ToString("N"));
    private readonly List<HubClient> _clients = [];
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_feed);
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients) await client.DisposeAsync();
        if (hub.IsAvailable) await Use(u => Done(u.SetFeedFolderAsync(null)));
        try { Directory.Delete(Path.GetDirectoryName(_feed)!, recursive: true); } catch (IOException) { }
    }

    private Task<T> Use<T>(Func<LabUpdateService, Task<T>> action) => hub.WithServiceAsync(action);
    private static async Task<bool> Done(Task task) { await task; return true; }

    /// <summary>Publishes version <paramref name="version"/> into the feed folder the way Publish-StudentUpdate.ps1 does.</summary>
    private void Publish(string version, bool sign = true)
    {
        var package = Encoding.UTF8.GetBytes("pretend zip " + version);
        File.WriteAllBytes(Path.Combine(_feed, "HasaStudent-" + version + ".zip"), package);
        var manifest = new UpdateManifest("HasaStudent", version, "HasaStudent-" + version + ".zip",
            Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant(), package.Length, DateTimeOffset.UtcNow, "Faster judge.");
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, UpdateManifest.JsonOptions));
        File.WriteAllBytes(Path.Combine(_feed, UpdateManifest.FileName), bytes);
        var sig = Path.Combine(_feed, UpdateManifest.FileName + UpdateSignature.FileSuffix);
        if (sign)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            File.WriteAllText(sig, UpdateSignature.Sign(bytes, key));
        }
        else File.Delete(sig);
    }

    private async Task<HubClient> StudentAsync(Section section, string number, string version = "0.9.0")
    {
        var client = new HubClient("PC-" + number, version, () => hub.Server.CreateHandler(), HttpTransportType.LongPolling);
        _clients.Add(client);
        await client.ProbeAsync(hub.Server.BaseAddress, Ct);
        await client.RegisterAsync(new RegisterRequest(number, "Cruz", "Ana", null, null, null, "secret123", section.EnrollmentCode), Ct);
        await client.LoginAsync(number, "secret123", Ct);
        await client.ConnectAsync(Ct);
        return client;
    }

    [Fact]
    public async Task The_feed_serves_only_the_manifest_its_signature_and_packages()
    {
        hub.RequireHub();
        var http = hub.Http();
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/update/manifest.json", Ct)).StatusCode);   // no folder chosen yet

        File.WriteAllText(Path.Combine(Path.GetDirectoryName(_feed)!, "secret.zip"), "outside the feed");
        File.WriteAllText(Path.Combine(_feed, "notes.txt"), "not a feed file");
        Publish("99.1.0");
        await Use(u => Done(u.SetFeedFolderAsync(_feed)));

        var manifest = await http.GetAsync("/update/manifest.json", Ct);
        Assert.Equal(HttpStatusCode.OK, manifest.StatusCode);
        Assert.Equal("99.1.0", UpdateManifest.Parse(await manifest.Content.ReadAsStringAsync(Ct)).Version);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/update/manifest.json.sig", Ct)).StatusCode);
        Assert.Equal("pretend zip 99.1.0", await http.GetStringAsync("/update/HasaStudent-99.1.0.zip", Ct));
        foreach (var path in new[] { "/update/notes.txt", "/update/..%2Fsecret.zip", "/update/%2E%2E%5Csecret.zip", "/update/missing.zip" })
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(path, Ct)).StatusCode);

        await Assert.ThrowsAsync<AccountException>(() => Use(u => Done(u.SetFeedFolderAsync(Path.Combine(_feed, "nope")))));
    }

    [Fact]
    public async Task Pushes_reach_only_out_of_date_pcs_that_arent_in_a_session()
    {
        hub.RequireHub();
        var (teacher, section) = await hub.CreateTeacherAsync("UPD");
        await hub.WithAccountsAsync((a, _) => a.ImportClassListAsync(teacher.TeacherId, section.SectionId,
            [.. new[] { "UPD-1", "UPD-2", "UPD-3" }.Select(n => new ClassListRow(n, "Cruz", "Ana", null))]));
        var idle = await StudentAsync(section, "UPD-1");
        var current = await StudentAsync(section, "UPD-2", version: "99.1.0");
        var seated = await StudentAsync(section, "UPD-3");

        // UPD-3 sits in a live session.
        var hello = await hub.WithAccountsAsync(async (_, db) => (await db.Problems.SingleAsync(p => p.ExternalKey!.StartsWith("101-"))).ProblemId);
        var activity = await hub.WithServiceAsync<ActivityService, int>(a => a.SaveAsync(teacher.TeacherId,
            new ActivityDraft(null, "Updates", 45, false, false, ShieldTrigger.OnAccepted, [new ActivityProblemDraft(hello, 10, [])])));
        var session = await hub.WithServiceAsync<SessionService, LabSession>(s => s.StartAsync(teacher.TeacherId, activity, section.SectionId));
        await seated.JoinSessionAsync(session.SessionPin, Ct);

        var received = new System.Collections.Concurrent.ConcurrentDictionary<string, UpdateNotice>();
        idle.UpdateAvailable += n => received["UPD-1"] = n;
        current.UpdateAvailable += n => received["UPD-2"] = n;
        seated.UpdateAvailable += n => received["UPD-3"] = n;

        // Nothing to push until a signed update is in the chosen folder.
        Assert.Contains("Choose", (await Use(u => u.StatusAsync())).Problem);
        await Assert.ThrowsAsync<AccountException>(() => Use(u => u.PushAsync()));
        Publish("99.1.0", sign: false);
        await Use(u => Done(u.SetFeedFolderAsync(_feed)));
        Assert.Contains("isn't signed", (await Use(u => u.StatusAsync())).Problem);
        await Assert.ThrowsAsync<AccountException>(() => Use(u => u.PushAsync()));

        Publish("99.1.0");
        var status = await Use(u => u.StatusAsync());
        Assert.Null(status.Problem);
        Assert.Equal("99.1.0", status.Feed!.Version);
        Assert.True(status.Feed.Signed && status.Feed.PackageFound && status.Feed.SizeMatches);
        var pcs = status.Pcs.Where(p => p.Machine.StartsWith("PC-UPD-", StringComparison.Ordinal)).ToDictionary(p => p.Machine);
        Assert.Equal(3, pcs.Count);
        Assert.False(pcs["PC-UPD-1"].UpToDate);
        Assert.True(pcs["PC-UPD-2"].UpToDate);
        Assert.True(pcs["PC-UPD-3"].InSession);

        var result = await Use(u => u.PushAsync());
        Assert.True(result.Sent >= 1 && result.InSession >= 1 && result.UpToDate >= 1);
        for (var i = 0; i < 100 && !received.ContainsKey("UPD-1"); i++) await Task.Delay(50, Ct);
        await Task.Delay(300, Ct);
        Assert.Equal("99.1.0", received["UPD-1"].Version);
        Assert.False(received.ContainsKey("UPD-2"));   // already up to date
        Assert.False(received.ContainsKey("UPD-3"));   // never during a session

        Assert.Equal(new Uri(hub.Server.BaseAddress, "update/"), idle.UpdateFeed);
    }
}
