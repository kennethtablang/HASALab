using System.IO.Compression;
using System.Net.Http;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using HasaLab.Core.Updates;

namespace HasaLab.Guard;

/// <summary>Reads update feed files. The real one is plain http(s) with no credentials and no redirects.</summary>
public interface IUpdateDownloader
{
    /// <summary>The whole file, refusing anything longer than <paramref name="maxBytes"/>.</summary>
    Task<byte[]> GetBytesAsync(Uri location, long maxBytes, CancellationToken ct);

    /// <summary>Saves the file to <paramref name="path"/>, refusing anything longer than <paramref name="maxBytes"/>.</summary>
    Task DownloadAsync(Uri location, string path, long maxBytes, CancellationToken ct);
}

/// <summary>Starts HASA Student again on the student's desktop, as that student.</summary>
public interface IAppLauncher
{
    /// <summary>Returns false when the Windows session no longer belongs to <paramref name="userSid"/> (they signed out).</summary>
    bool StartAsUser(string exePath, int sessionId, string userSid);
}

public sealed class UpdateInstallerOptions
{
    /// <summary>The folder holding HasaStudent.exe (HASA Guard lives in its <c>Guard</c> subfolder).</summary>
    public required string InstallFolder { get; init; }

    /// <summary>Downloads and staging, inside HASA Guard's admin-only data folder.</summary>
    public required string WorkFolder { get; init; }

    /// <summary>Whether the install folder (and its lab settings file) can only be changed by administrators.</summary>
    public required Func<bool> InstallFolderTrusted { get; init; }

    /// <summary>Whether HASA Student is still running from the install folder (any user).</summary>
    public required Func<bool> StudentRunning { get; init; }

    public TimeSpan WaitForClose { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>After a failed attempt, the next one waits this long, so a student can't make the Guard download over and over.</summary>
    public TimeSpan RetryAfterFailure { get; init; } = TimeSpan.FromMinutes(5);

    public long MaxPackageBytes { get; init; } = 3L * 1024 * 1024 * 1024;
}

/// <summary>
/// HASA Guard's lab-wide update install (§18.3, Phase 12). HASA Student lives in Program Files, which students (standard
/// users) can't change, so the Guard, running as LocalSystem, installs updates the teacher pushes. Because the Guard
/// acts with full rights on a request any student's HASA Student can send, it trusts nothing from the request except
/// where to look, and checks everything itself:
/// <list type="bullet">
/// <item>The feed must be an <c>http(s)</c> address: never a file path or share, so the service never signs in to a
/// server a student names.</item>
/// <item>The publisher keys come only from the admin-only install folder: <c>updatePublicKeys</c> in the lab-wide
/// <c>hasa-student.json</c>, and the key built into the installed HasaStudent.dll. The manifest's ECDSA signature must
/// match one of them; the product must be HASA Student; the package a plain <c>.zip</c> name beside the manifest;
/// the version newer than the installed one (no rollback); the download no bigger than the signed size, and its
/// SHA-256 equal to the signed one.</item>
/// <item>The zip is extracted entry by entry, and only into the staging folder. HASA Guard's own folder and the lab's
/// <c>hasa-student.json</c> are never replaced.</item>
/// <item>Never while the PC is locked down for a session; one install at a time; a pause after a failure.</item>
/// <item>The old files are kept until the copy has finished, and put back if it fails.</item>
/// </list>
/// </summary>
public sealed class UpdateInstaller(UpdateInstallerOptions options, IUpdateDownloader downloader, IAppLauncher launcher,
    Func<bool> isLockedDown, TimeProvider clock, Action<string> log)
{
    public const string ProductName = "HasaStudent";
    public const string StudentExe = "HasaStudent.exe";
    public const string StudentDll = "HasaStudent.dll";
    public const string LabSettingsFile = "hasa-student.json";
    public const string GuardFolder = "Guard";
    private const long MaxManifestBytes = 256 * 1024;
    private const long MaxSignatureBytes = 4 * 1024;

    private readonly Lock _gate = new();
    private bool _busy;
    private DateTimeOffset _blockedUntil;

    /// <summary>Progress, "ready: close HASA Student" and failures, for HASA Student. Raised on the installer's thread.</summary>
    public event Action<GuardEvent>? Event;

    public bool IsBusy
    {
        get { lock (_gate) return _busy; }
    }

    /// <summary>Starts an install in the background (see <see cref="RunAsync"/>), unless one is already running.</summary>
    public void Request(GuardClient client, string? feed)
    {
        if (!TryStart(out var refusal))
        {
            Fail(refusal!, retryable: false);
            return;
        }
        _ = Task.Run(() => RunCoreAsync(client, feed, CancellationToken.None));
    }

    /// <summary>The whole install, awaited (tests).</summary>
    public async Task<bool> RunAsync(GuardClient client, string? feed, CancellationToken ct = default)
    {
        if (!TryStart(out var refusal))
        {
            Fail(refusal!, retryable: false);
            return false;
        }
        return await RunCoreAsync(client, feed, ct);
    }

    private bool TryStart(out string? refusal)
    {
        lock (_gate)
        {
            refusal = _busy ? "An update is already being installed."
                : clock.GetUtcNow() < _blockedUntil ? "The last update attempt failed. Try again in a few minutes."
                : null;
            if (refusal is not null) return false;
            _busy = true;
            return true;
        }
    }

    private async Task<bool> RunCoreAsync(GuardClient client, string? feed, CancellationToken ct)
    {
        try
        {
            return await InstallAsync(client, feed, ct) is not null;
        }
        catch (UpdateRefusedException e)
        {
            Fail(e.Message, e.Retryable);
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException
                                       or JsonException or FormatException or TaskCanceledException or UriFormatException)
        {
            log($"Update failed: {e.Message}");
            Fail("The update couldn't be installed: " + Describe(e), retryable: true);
            return false;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Anything else (a signed but incomplete manifest, a process that can't be inspected…) still ends the request
            // with an answer, and with the retry pause, rather than vanishing in the background task.
            log($"Update failed unexpectedly: {e}");
            Fail("The update couldn't be installed because of an unexpected error (details in HASA Guard's log).", retryable: true);
            return false;
        }
        finally
        {
            TryDelete(options.WorkFolder);   // downloads, staging and backups: nothing is kept
            lock (_gate) _busy = false;
        }
    }

    /// <summary>Returns the installed version, or null when there was nothing newer.</summary>
    private async Task<string?> InstallAsync(GuardClient client, string? feed, CancellationToken ct)
    {
        if (isLockedDown()) throw new UpdateRefusedException("Updates can't be installed during a session.");
        var manifestUri = FeedManifest(feed);
        if (!options.InstallFolderTrusted())
            throw new UpdateRefusedException("HASA Student isn't installed in a folder only administrators can change, so HASA Guard won't update it. Ask the technician to reinstall it.");
        var keys = TrustedKeys();
        if (keys.Count == 0)
            throw new UpdateRefusedException("This PC has no update publisher key, so it can't tell real updates from fake ones. Ask the technician.");
        var installed = InstalledVersion() ?? throw new UpdateRefusedException("HASA Student's installed version couldn't be read.");

        // 1. The signed manifest.
        Progress("Checking the update…");
        var manifestBytes = await downloader.GetBytesAsync(manifestUri, MaxManifestBytes, ct);
        var signature = System.Text.Encoding.ASCII.GetString(
            await downloader.GetBytesAsync(new Uri(manifestUri.AbsoluteUri + UpdateSignature.FileSuffix), MaxSignatureBytes, ct));
        if (!UpdateSignature.Verify(manifestBytes, signature, keys))
            throw new UpdateRefusedException("The update isn't signed by this lab's publisher, so it was refused.", retryable: true);
        var manifest = UpdateManifest.Parse(System.Text.Encoding.UTF8.GetString(manifestBytes));
        if (!string.Equals(manifest.Product, ProductName, StringComparison.OrdinalIgnoreCase))
            throw new UpdateRefusedException($"The update is for \"{manifest.Product}\", not HASA Student.", retryable: true);
        if (!UpdateSignature.IsSafePackageName(manifest.Package) || !manifest.Package.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new UpdateRefusedException("HASA Guard installs only .zip packages kept beside the manifest.", retryable: true);
        if (!manifest.IsNewerThan(installed))
        {
            Event?.Invoke(new GuardEvent(GuardEventKind.UpdateUpToDate, Message: $"HASA Student is up to date (version {installed.ToString(3)})."));
            return null;
        }
        if (manifest.SizeBytes <= 0 || manifest.SizeBytes > options.MaxPackageBytes)
            throw new UpdateRefusedException("The update's size is missing or too large.", retryable: true);
        var version = manifest.ParsedVersion.ToString(3);

        // 2. The package, exactly as signed.
        var work = Path.Combine(options.WorkFolder, version);
        TryDelete(work);
        Directory.CreateDirectory(work);
        var package = Path.Combine(work, "package.zip");
        Progress($"Downloading version {version}…");
        await downloader.DownloadAsync(new Uri(manifestUri, Uri.EscapeDataString(manifest.Package)), package, manifest.SizeBytes, ct);
        var sha = await UpdateManifest.ComputeSha256Async(package, ct);
        if (!string.Equals(sha, manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new UpdateRefusedException("The downloaded update failed its integrity check (SHA-256), so it was refused.", retryable: true);

        // 3. Unpacked into staging only.
        var staging = Path.Combine(work, "app");
        var files = Extract(package, staging, maxTotal: Math.Max(manifest.SizeBytes * 20, 512L * 1024 * 1024));
        if (files.Count == 0 || !files.Contains(StudentExe, StringComparer.OrdinalIgnoreCase))
            throw new UpdateRefusedException($"The update package has no {StudentExe}.", retryable: true);

        // 4. HASA Student closes, then its files are replaced.
        Event?.Invoke(new GuardEvent(GuardEventKind.UpdateReady, Message: version));
        log($"Update {version} verified; waiting for HASA Student to close.");
        var deadline = clock.GetUtcNow() + options.WaitForClose;
        while (options.StudentRunning())
        {
            if (clock.GetUtcNow() > deadline) throw new UpdateRefusedException("HASA Student didn't close, so the update wasn't installed.", retryable: true);
            await Task.Delay(TimeSpan.FromMilliseconds(250), clock, ct);
        }
        if (isLockedDown()) throw new UpdateRefusedException("A session started, so the update wasn't installed.", retryable: true);
        Apply(staging, files, Path.Combine(work, "backup"));
        log($"HASA Student updated from {installed.ToString(3)} to {version}.");

        // 5. Back on the student's desktop.
        if (!launcher.StartAsUser(Path.Combine(options.InstallFolder, StudentExe), client.SessionId, client.UserSid))
            log("HASA Student wasn't restarted: the student signed out. It starts at their next sign-in.");
        return version;
    }

    /// <summary>
    /// The feed's <c>manifest.json</c>. Only absolute http(s) addresses: a file path or <c>\\server\share</c> would make
    /// this service (LocalSystem) open a location a student chose, and sign in to it.
    /// </summary>
    public static Uri FeedManifest(string? feed)
    {
        if (string.IsNullOrWhiteSpace(feed) || !Uri.TryCreate(feed.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
            throw new UpdateRefusedException("HASA Guard installs updates only from an http address (HASA Hub's /update/ feed).");
        if (uri.AbsolutePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return uri;
        return new Uri(uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/"), UpdateManifest.FileName);
    }

    /// <summary>The publisher keys this PC trusts, read only from the admin-only install folder.</summary>
    public IReadOnlyList<string> TrustedKeys()
    {
        var keys = new List<string>();
        try
        {
            var settings = Path.Combine(options.InstallFolder, LabSettingsFile);
            if (File.Exists(settings)
                && JsonNode.Parse(File.ReadAllText(settings), documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })
                    ?["updatePublicKeys"] is JsonArray array)
                keys.AddRange(array.Select(k => k?.GetValueKind() == JsonValueKind.String ? k.GetValue<string>() : null).OfType<string>());
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            log($"The lab settings file couldn't be read: {e.Message}");
        }
        if (AssemblyMetadata.Read(Path.Combine(options.InstallFolder, StudentDll), "HasaUpdatePublicKey") is { } embedded) keys.Add(embedded);
        return [.. keys.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim()).Distinct()];
    }

    /// <summary>The installed HASA Student's version (its informational version, as HASA Student reports it).</summary>
    public Version? InstalledVersion()
    {
        var dll = Path.Combine(options.InstallFolder, StudentDll);
        try
        {
            if (!File.Exists(dll)) return null;
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(dll);
            var text = info.ProductVersion ?? info.FileVersion;
            return text is null ? null : UpdateManifest.ParseVersion(text);
        }
        catch (Exception e) when (e is FormatException or IOException or FileNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Unpacks the zip into <paramref name="staging"/> and returns the files to install, relative to the app folder
    /// (the one holding HasaStudent.exe). Entries that would land outside staging are refused; HASA Guard's folder and
    /// the lab settings file are left out.
    /// </summary>
    public static List<string> Extract(string package, string staging, long maxTotal)
    {
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        Directory.CreateDirectory(staging);
        var root = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
        long total = 0;
        using (var zip = ZipFile.OpenRead(package))
        {
            foreach (var entry in zip.Entries)
            {
                var target = Path.GetFullPath(Path.Combine(root, entry.FullName.Replace('\\', '/')));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    throw new UpdateRefusedException("The update package contains a path outside its folder, so it was refused.", retryable: true);
                if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\')) { Directory.CreateDirectory(target); continue; }
                total += entry.Length;
                if (total > maxTotal) throw new UpdateRefusedException("The update package unpacks to more than expected, so it was refused.", retryable: true);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                entry.ExtractToFile(target, overwrite: false);
            }
        }

        // The app folder is the one holding HasaStudent.exe (the zip may wrap it in a folder).
        var appRoot = File.Exists(Path.Combine(staging, StudentExe)) ? staging
            : Directory.EnumerateFiles(staging, StudentExe, SearchOption.AllDirectories).Select(Path.GetDirectoryName).FirstOrDefault();
        if (appRoot is null) return [];
        if (!string.Equals(Path.GetFullPath(appRoot), Path.GetFullPath(staging), StringComparison.OrdinalIgnoreCase))
        {
            // Move the app folder's contents up to staging so the relative paths are the install folder's.
            var lifted = staging + ".root";
            Directory.Move(appRoot, lifted);
            Directory.Delete(staging, recursive: true);
            Directory.Move(lifted, staging);
        }
        return [.. Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(staging, f))
            .Where(IsInstallable)];
    }

    /// <summary>Everything but HASA Guard's own folder (it can't replace itself, and its data must stay) and the lab's settings.</summary>
    public static bool IsInstallable(string relative)
    {
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parts.Length > 1 && string.Equals(parts[0], GuardFolder, StringComparison.OrdinalIgnoreCase)) return false;
        return !(parts.Length == 1 && string.Equals(parts[0], LabSettingsFile, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Copies the new files over the old ones; every file it replaces is backed up first and put back if anything fails.</summary>
    private void Apply(string staging, IReadOnlyList<string> files, string backup)
    {
        var install = Path.GetFullPath(options.InstallFolder) + Path.DirectorySeparatorChar;
        var replaced = new List<string>();
        var added = new List<string>();
        try
        {
            foreach (var relative in files)
            {
                var target = Path.GetFullPath(Path.Combine(install, relative));
                if (!target.StartsWith(install, StringComparison.OrdinalIgnoreCase)) continue;
                if (File.Exists(target))
                {
                    var saved = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                    File.Copy(target, saved, overwrite: true);
                    replaced.Add(relative);
                }
                else added.Add(relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(Path.Combine(staging, relative), target, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log($"Copying the update failed ({e.Message}); putting the old version back.");
            foreach (var relative in replaced)
            {
                try { File.Copy(Path.Combine(backup, relative), Path.Combine(install, relative), overwrite: true); }
                catch (Exception again) when (again is IOException or UnauthorizedAccessException) { log($"Couldn't put back {relative}: {again.Message}"); }
            }
            foreach (var relative in added) TryDeleteFile(Path.Combine(install, relative));
            throw new UpdateRefusedException("The update couldn't replace HASA Student's files, so the old version was kept.", retryable: true);
        }
    }

    private void Progress(string message) => Event?.Invoke(new GuardEvent(GuardEventKind.UpdateProgress, Message: message));

    private void Fail(string message, bool retryable)
    {
        if (retryable) lock (_gate) _blockedUntil = clock.GetUtcNow() + options.RetryAfterFailure;
        log($"Update refused: {message}");
        Event?.Invoke(new GuardEvent(GuardEventKind.UpdateFailed, Message: message));
    }

    private static string Describe(Exception e) => e switch
    {
        HttpRequestException { StatusCode: { } code } => $"the update server answered {(int)code}.",
        HttpRequestException => "the update server can't be reached.",
        TaskCanceledException => "the update server took too long to answer.",
        JsonException or FormatException => "the update information is damaged.",
        InvalidDataException => "the package is damaged.",
        _ => e.Message,
    };

    private static void TryDelete(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static void TryDeleteFile(string file)
    {
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>A refusal with a message for the student; <see cref="Retryable"/> failures start the retry pause.</summary>
public sealed class UpdateRefusedException(string message, bool retryable = false) : Exception(message)
{
    public bool Retryable { get; } = retryable;
}

/// <summary>Reads <c>[assembly: AssemblyMetadata(key, value)]</c> from a DLL without loading it.</summary>
public static class AssemblyMetadata
{
    public static string? Read(string path, string key)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) return null;
            var md = pe.GetMetadataReader();
            foreach (var handle in md.GetAssemblyDefinition().GetCustomAttributes())
            {
                var attribute = md.GetCustomAttribute(handle);
                if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
                var ctor = md.GetMemberReference((MemberReferenceHandle)attribute.Constructor);
                if (ctor.Parent.Kind != HandleKind.TypeReference) continue;
                var type = md.GetTypeReference((TypeReferenceHandle)ctor.Parent);
                if (md.GetString(type.Name) != "AssemblyMetadataAttribute" || md.GetString(type.Namespace) != "System.Reflection") continue;
                var blob = md.GetBlobReader(attribute.Value);
                if (blob.ReadUInt16() != 1) continue;   // custom attribute prolog
                if (blob.ReadSerializedString() == key) return blob.ReadSerializedString();
            }
        }
        catch (Exception e) when (e is IOException or BadImageFormatException or UnauthorizedAccessException)
        {
        }
        return null;
    }
}

/// <summary>Plain http(s): no proxy, no credentials, no redirects, size-capped.</summary>
public sealed class HttpUpdateDownloader : IUpdateDownloader, IDisposable
{
    private readonly HttpClient _http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        Credentials = null,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(15),
    }) { Timeout = TimeSpan.FromMinutes(30) };

    public async Task<byte[]> GetBytesAsync(Uri location, long maxBytes, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await CopyAsync(location, buffer, maxBytes, ct);
        return buffer.ToArray();
    }

    public async Task DownloadAsync(Uri location, string path, long maxBytes, CancellationToken ct)
    {
        await using var file = File.Create(path);
        await CopyAsync(location, file, maxBytes, ct);
    }

    private async Task CopyAsync(Uri location, Stream output, long maxBytes, CancellationToken ct)
    {
        using var response = await _http.GetAsync(location, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > maxBytes) throw new InvalidDataException("The file is larger than expected.");
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > maxBytes) throw new InvalidDataException("The file is larger than expected.");
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }

    public void Dispose() => _http.Dispose();
}
