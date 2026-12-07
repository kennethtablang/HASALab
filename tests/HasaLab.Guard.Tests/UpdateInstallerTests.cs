using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HasaLab.Core.Updates;

namespace HasaLab.Guard.Tests;

/// <summary>Serves feed files from memory, like an http feed would.</summary>
public sealed class FakeDownloader : IUpdateDownloader
{
    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<Uri> Requested { get; } = [];

    public Task<byte[]> GetBytesAsync(Uri location, long maxBytes, CancellationToken ct)
    {
        Requested.Add(location);
        if (!Files.TryGetValue(location.AbsoluteUri, out var bytes)) throw new HttpRequestException("not found", null, System.Net.HttpStatusCode.NotFound);
        if (bytes.Length > maxBytes) throw new InvalidDataException("The file is larger than expected.");
        return Task.FromResult(bytes);
    }

    public async Task DownloadAsync(Uri location, string path, long maxBytes, CancellationToken ct) =>
        await File.WriteAllBytesAsync(path, await GetBytesAsync(location, maxBytes, ct), ct);
}

public sealed class FakeLauncher : IAppLauncher
{
    public List<(string Exe, int Session, string Sid)> Started { get; } = [];

    public bool StartAsUser(string exePath, int sessionId, string userSid)
    {
        Started.Add((exePath, sessionId, userSid));
        return true;
    }
}

/// <summary>
/// HASA Guard installing pushed updates (§18.3): only signed, newer HASA Student packages from an http feed, never its
/// own files or the lab settings, never during a lockdown, and the old version back if the copy fails.
/// </summary>
public sealed class UpdateInstallerTests : IDisposable
{
    private const string Feed = "http://teacher-pc:5080/update/";
    private static readonly GuardClient Student = new(4321, 2, "S-1-5-21-1-2-3-1001");

    private readonly string _root = Path.Combine(Path.GetTempPath(), "HasaGuardUpdateTests", Guid.NewGuid().ToString("N"));
    private readonly string _install;
    private readonly ECDsa _publisher = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly FakeDownloader _feed = new();
    private readonly FakeLauncher _launcher = new();
    private readonly List<GuardEvent> _events = [];
    private readonly Version _installed;
    private bool _lockedDown;
    private bool _studentRunning;

    public UpdateInstallerTests()
    {
        _install = Path.Combine(_root, "HASA Lab");
        Directory.CreateDirectory(Path.Combine(_install, "Guard"));
        Directory.CreateDirectory(Path.Combine(_install, "tools"));
        // A real DLL so the installed version can be read the way the service reads it.
        File.Copy(typeof(UpdateInstaller).Assembly.Location, Path.Combine(_install, UpdateInstaller.StudentDll));
        File.WriteAllText(Path.Combine(_install, UpdateInstaller.StudentExe), "old exe");
        File.WriteAllText(Path.Combine(_install, "app.dll"), "old app");
        File.WriteAllText(Path.Combine(_install, "Guard", "HasaGuard.exe"), "the guard");
        File.WriteAllText(Path.Combine(_install, "tools", "keep.txt"), "not in the package");
        File.WriteAllText(Path.Combine(_install, UpdateInstaller.LabSettingsFile),
            JsonSerializer.Serialize(new { hubAddress = "auto", updatePublicKeys = new[] { UpdateSignature.ExportPublicKey(_publisher) } }));
        _installed = UpdateManifest.ParseVersion(FileVersionInfo.GetVersionInfo(Path.Combine(_install, UpdateInstaller.StudentDll)).ProductVersion!);
    }

    public void Dispose()
    {
        _publisher.Dispose();
        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    private UpdateInstaller Installer(bool trusted = true, TimeSpan? waitForClose = null)
    {
        var installer = new UpdateInstaller(new UpdateInstallerOptions
        {
            InstallFolder = _install,
            WorkFolder = Path.Combine(_root, "guard-data", "updates"),
            InstallFolderTrusted = () => trusted,
            StudentRunning = () => _studentRunning,
            WaitForClose = waitForClose ?? TimeSpan.FromSeconds(5),
        }, _feed, _launcher, () => _lockedDown, TimeProvider.System, _ => { });
        installer.Event += _events.Add;
        return installer;
    }

    private string NewerVersion => $"{_installed.Major}.{_installed.Minor + 1}.0";

    private static byte[] Zip(Dictionary<string, string> entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, text) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(text);
            }
        return buffer.ToArray();
    }

    private static Dictionary<string, string> GoodPackage() => new()
    {
        [UpdateInstaller.StudentExe] = "new exe",
        ["app.dll"] = "new app",
        ["content/new-problem.json"] = "{}",
        ["Guard/HasaGuard.exe"] = "a replaced guard",
        [UpdateInstaller.LabSettingsFile] = "{\"updatePublicKeys\":[\"attacker\"]}",
    };

    /// <summary>Publishes a package to the fake feed: manifest, signature (by <paramref name="signer"/>) and zip.</summary>
    private void Publish(string version, byte[] package, ECDsa? signer = null, string product = "HasaStudent", string packageName = "HasaStudent.zip",
        byte[]? servedPackage = null)
    {
        var manifest = new UpdateManifest(product, version, packageName, Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant(),
            package.Length, DateTimeOffset.UtcNow);
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, UpdateManifest.JsonOptions));
        _feed.Files[Feed + "manifest.json"] = bytes;
        _feed.Files[Feed + "manifest.json.sig"] = Encoding.ASCII.GetBytes(UpdateSignature.Sign(bytes, signer ?? _publisher));
        _feed.Files[Feed + Uri.EscapeDataString(packageName)] = servedPackage ?? package;
    }

    private string Read(string relative) => File.ReadAllText(Path.Combine(_install, relative));

    private string? FailureMessage => _events.LastOrDefault(e => e.Kind == GuardEventKind.UpdateFailed)?.Message;

    private void AssertUnchanged()
    {
        Assert.Equal("old exe", Read(UpdateInstaller.StudentExe));
        Assert.Equal("old app", Read("app.dll"));
        Assert.Empty(_launcher.Started);
    }

    [Fact]
    public async Task A_signed_newer_update_replaces_the_student_app_and_starts_it_again()
    {
        Publish(NewerVersion, Zip(GoodPackage()));

        Assert.True(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));

        Assert.Equal("new exe", Read(UpdateInstaller.StudentExe));
        Assert.Equal("new app", Read("app.dll"));
        Assert.Equal("{}", Read(Path.Combine("content", "new-problem.json")));
        Assert.Equal("not in the package", Read(Path.Combine("tools", "keep.txt")));   // files the package lacks stay
        Assert.Equal("the guard", Read(Path.Combine("Guard", "HasaGuard.exe")));       // never its own files
        Assert.DoesNotContain("attacker", Read(UpdateInstaller.LabSettingsFile));      // never the lab's settings
        Assert.Contains(_events, e => e.Kind == GuardEventKind.UpdateReady && e.Message == NewerVersion);
        Assert.Equal((Path.Combine(_install, UpdateInstaller.StudentExe), 2, Student.UserSid), Assert.Single(_launcher.Started));
        Assert.False(Directory.Exists(Path.Combine(_root, "guard-data", "updates")));   // nothing left behind
    }

    [Fact]
    public async Task A_package_inside_a_folder_is_installed_from_the_folder_holding_the_app()
    {
        Publish(NewerVersion, Zip(GoodPackage().ToDictionary(p => "HasaStudent-1/" + p.Key, p => p.Value)));
        Assert.True(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Equal("new app", Read("app.dll"));
        Assert.False(Directory.Exists(Path.Combine(_install, "HasaStudent-1")));
    }

    [Fact]
    public async Task Updates_not_signed_by_the_labs_publisher_are_refused()
    {
        using var stranger = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Publish(NewerVersion, Zip(GoodPackage()), signer: stranger);

        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("isn't signed", FailureMessage);
        AssertUnchanged();
    }

    [Fact]
    public async Task A_package_that_differs_from_the_signed_one_is_refused()
    {
        var real = Zip(GoodPackage());
        var swapped = Zip(new Dictionary<string, string> { [UpdateInstaller.StudentExe] = "malware" });
        Publish(NewerVersion, real, servedPackage: swapped);   // same size not needed: the signed size caps it, the hash catches it

        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        AssertUnchanged();
        Assert.True(FailureMessage!.Contains("integrity", StringComparison.Ordinal) || FailureMessage.Contains("larger", StringComparison.Ordinal), FailureMessage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task The_same_or_an_older_version_is_never_installed(int minorOffset)
    {
        Publish($"{_installed.Major}.{Math.Max(0, _installed.Minor + minorOffset)}.{Math.Max(0, _installed.Build)}", Zip(GoodPackage()));

        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        AssertUnchanged();
        Assert.DoesNotContain(_events, e => e.Kind == GuardEventKind.UpdateReady);
        Assert.Contains("up to date", Assert.Single(_events, e => e.Kind == GuardEventKind.UpdateUpToDate).Message);   // HASA Student stops waiting
    }

    [Fact]
    public async Task An_unexpected_error_still_ends_the_request_with_a_failure_and_a_retry_pause()
    {
        // Signed, but missing its SHA-256: not one of the expected failures.
        var package = Zip(GoodPackage());
        Publish(NewerVersion, package);
        var json = System.Text.Json.Nodes.JsonNode.Parse(_feed.Files[Feed + "manifest.json"])!.AsObject();
        json.Remove("sha256");
        var bytes = Encoding.UTF8.GetBytes(json.ToJsonString());
        _feed.Files[Feed + "manifest.json"] = bytes;
        _feed.Files[Feed + "manifest.json.sig"] = Encoding.ASCII.GetBytes(UpdateSignature.Sign(bytes, _publisher));

        var installer = Installer();
        Assert.False(await installer.RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        AssertUnchanged();
        Assert.Contains("unexpected error", FailureMessage);
        Assert.False(await installer.RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("Try again in a few minutes", FailureMessage);   // the retry pause applies
    }

    [Fact]
    public async Task Only_student_app_zip_packages_are_installed()
    {
        Publish(NewerVersion, Zip(GoodPackage()), product: "HasaConsole");
        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("not HASA Student", FailureMessage);

        await Task.Delay(10, TestContext.Current.CancellationToken);
        Publish(NewerVersion, Zip(GoodPackage()), packageName: "setup.exe");
        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains(".zip", FailureMessage);
        AssertUnchanged();
    }

    [Theory]
    [InlineData(@"C:\updates")]
    [InlineData(@"\\attacker-pc\share")]
    [InlineData("file:///C:/updates/")]
    [InlineData("ftp://teacher-pc/update/")]
    [InlineData("http://student:secret@teacher-pc/update/")]
    [InlineData("")]
    public async Task Only_http_feeds_are_used(string feed)
    {
        Assert.Throws<UpdateRefusedException>(() => UpdateInstaller.FeedManifest(feed));
        Assert.False(await Installer().RunAsync(Student, feed, TestContext.Current.CancellationToken));
        Assert.Empty(_feed.Requested);
        AssertUnchanged();
    }

    [Fact]
    public void Http_feeds_point_at_their_manifest()
    {
        Assert.Equal("http://teacher-pc:5080/update/manifest.json", UpdateInstaller.FeedManifest("http://teacher-pc:5080/update").AbsoluteUri);
        Assert.Equal("https://lab/feed/manifest.json", UpdateInstaller.FeedManifest("https://lab/feed/manifest.json").AbsoluteUri);
    }

    [Fact]
    public async Task Zip_entries_that_escape_the_folder_are_refused()
    {
        var package = GoodPackage();
        package["../../escaped.txt"] = "planted";
        Publish(NewerVersion, Zip(package));

        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("outside its folder", FailureMessage);
        Assert.Empty(Directory.EnumerateFiles(_root, "escaped.txt", SearchOption.AllDirectories));
        AssertUnchanged();
    }

    [Fact]
    public async Task Nothing_is_installed_during_a_lockdown_or_from_an_untrusted_folder()
    {
        Publish(NewerVersion, Zip(GoodPackage()));
        _lockedDown = true;
        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("during a session", FailureMessage);

        _lockedDown = false;
        Assert.False(await Installer(trusted: false).RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("only administrators", FailureMessage);

        File.WriteAllText(Path.Combine(_install, UpdateInstaller.LabSettingsFile), "{}");   // no publisher key
        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("no update publisher key", FailureMessage);
        AssertUnchanged();
    }

    [Fact]
    public async Task If_the_student_app_doesnt_close_nothing_changes_and_retries_wait()
    {
        Publish(NewerVersion, Zip(GoodPackage()));
        _studentRunning = true;
        var installer = Installer(waitForClose: TimeSpan.FromMilliseconds(400));

        Assert.False(await installer.RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("didn't close", FailureMessage);
        AssertUnchanged();

        _studentRunning = false;
        Assert.False(await installer.RunAsync(Student, Feed, TestContext.Current.CancellationToken));   // a pause after a failure
        Assert.Contains("Try again in a few minutes", FailureMessage);
    }

    [Fact]
    public async Task When_a_file_cant_be_replaced_the_old_version_is_put_back()
    {
        var package = GoodPackage();
        package["zz-locked.dll"] = "new locked";
        Publish(NewerVersion, Zip(package));
        var locked = Path.Combine(_install, "zz-locked.dll");
        File.WriteAllText(locked, "old locked");
        File.SetAttributes(locked, FileAttributes.ReadOnly);   // copied last, after the others were replaced

        Assert.False(await Installer().RunAsync(Student, Feed, TestContext.Current.CancellationToken));
        Assert.Contains("old version was kept", FailureMessage);
        AssertUnchanged();
        Assert.False(File.Exists(Path.Combine(_install, "content", "new-problem.json")));   // added files removed again
    }

    [Fact]
    public void Assembly_metadata_is_read_without_loading_the_dll()
    {
        Assert.Equal("read-without-loading", AssemblyMetadata.Read(typeof(UpdateInstallerTests).Assembly.Location, "HasaGuardTestValue"));
        Assert.Null(AssemblyMetadata.Read(typeof(UpdateInstallerTests).Assembly.Location, "HasaUpdatePublicKey"));
        Assert.Null(AssemblyMetadata.Read(Path.Combine(_install, UpdateInstaller.StudentExe), "HasaGuardTestValue"));   // not a DLL
    }
}
