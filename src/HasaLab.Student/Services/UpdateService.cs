using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using HasaLab.Core.Updates;

namespace HasaLab.Student.Services;

public enum UpdateCheckStatus { NoSource, UpToDate, Available, Failed }

public sealed record UpdateCheckResult(UpdateCheckStatus Status, UpdateManifest? Manifest = null, string? Error = null)
{
    public DateTimeOffset CheckedAt { get; } = DateTimeOffset.Now;
}

/// <summary>
/// Finds, downloads and installs HASA Student updates (§18.3). The feed is a <c>manifest.json</c> on a web
/// server (HASA Console's <c>/update</c> endpoint, or any http server) or in a shared folder.
/// <list type="number">
/// <item>The manifest must carry a valid publisher signature (<c>manifest.json.sig</c>, <see cref="UpdateSignature"/>)
/// from a key built into the app or listed in the lab-wide <c>hasa-student.json</c>; otherwise it is ignored.
/// This makes plain-http LAN feeds and shared folders safe: changing the files breaks the signature.</item>
/// <item>The package must be a file name in the manifest's own folder, and its SHA-256 must match the signed manifest.</item>
/// <item>Only newer versions are offered, so an old signed manifest can't roll a PC back.</item>
/// <item>Nothing is installed without someone clicking Install.</item>
/// </list>
/// </summary>
public sealed class UpdateService(Func<string?> feed, Func<IReadOnlyList<string>>? trustedKeys = null)
{
    public const string ProductName = "HasaStudent";
    private const string ExecutableName = "HasaStudent.exe";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private static readonly string WorkDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "updates");

    public static Version CurrentVersion { get; } = ReadCurrentVersion();

    /// <summary>"0.4.0", without build metadata.</summary>
    public static string CurrentVersionText => $"{CurrentVersion.Major}.{CurrentVersion.Minor}.{Math.Max(CurrentVersion.Build, 0)}";

    public string? Feed => string.IsNullOrWhiteSpace(feed()) ? null : feed()!.Trim();

    /// <summary>The key built in at publish time (<c>-p:HasaUpdatePublicKey=…</c>), if any.</summary>
    public static string? EmbeddedPublicKey { get; } = typeof(UpdateService).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "HasaUpdatePublicKey")?.Value;

    public IReadOnlyList<string> TrustedKeys =>
        [.. new[] { EmbeddedPublicKey }.Concat(trustedKeys?.Invoke() ?? StudentSettings.MachineUpdatePublicKeys())
            .Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k!.Trim()).Distinct()];

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        if (Feed is not { } source) return new UpdateCheckResult(UpdateCheckStatus.NoSource);
        try
        {
            var keys = TrustedKeys;
            if (keys.Count == 0)
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error:
                    "this copy of HASA Student has no update publisher key, so it can't tell real updates from fake ones. Ask your instructor.");
            var location = ManifestLocation(source);
            var bytes = await ReadBytesAsync(location, ct);
            string signature;
            try
            {
                signature = System.Text.Encoding.ASCII.GetString(await ReadBytesAsync(new Uri(location.AbsoluteUri + UpdateSignature.FileSuffix), ct));
            }
            catch (Exception e) when (e is FileNotFoundException or HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound })
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "the update isn't signed by the publisher, so it was ignored.");
            }
            if (!UpdateSignature.Verify(bytes, signature, keys))
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "the update's publisher signature is not valid, so it was ignored.");

            var manifest = UpdateManifest.Parse(System.Text.Encoding.UTF8.GetString(bytes));
            if (!UpdateSignature.IsSafePackageName(manifest.Package))
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: "the update names a package outside its own folder, so it was ignored.");
            if (!string.Equals(manifest.Product, ProductName, StringComparison.OrdinalIgnoreCase))
                return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: $"The update source is for \"{manifest.Product}\", not HASA Student.");
            return manifest.IsNewerThan(CurrentVersion)
                ? new UpdateCheckResult(UpdateCheckStatus.Available, manifest)
                : new UpdateCheckResult(UpdateCheckStatus.UpToDate, manifest);
        }
        catch (Exception e) when (e is IOException or HttpRequestException or JsonException or FormatException
                                       or UnauthorizedAccessException or TaskCanceledException or UriFormatException
                                       && !ct.IsCancellationRequested)
        {
            return new UpdateCheckResult(UpdateCheckStatus.Failed, Error: Describe(e));
        }
    }

    /// <summary>Downloads (or copies) the package and verifies its SHA-256. Returns the local path.</summary>
    public async Task<string> DownloadAsync(UpdateManifest manifest, IProgress<double>? progress, CancellationToken ct = default)
    {
        var source = Feed ?? throw new InvalidOperationException("No update source is set.");
        if (!UpdateSignature.IsSafePackageName(manifest.Package))
            throw new InvalidDataException("The update names a package outside its own folder.");
        var package = PackageLocation(source, manifest.Package);
        var directory = Path.Combine(WorkDirectory, manifest.Version);
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, Path.GetFileName(package.IsFile ? package.LocalPath : package.AbsolutePath));

        await using (var output = File.Create(target))
        {
            Stream input;
            long? total;
            HttpResponseMessage? response = null;
            if (package.IsFile)
            {
                input = File.OpenRead(package.LocalPath);
                total = input.Length;
            }
            else
            {
                response = await Http.GetAsync(package, HttpCompletionOption.ResponseHeadersRead, ct);
                response.EnsureSuccessStatusCode();
                total = response.Content.Headers.ContentLength;
                input = await response.Content.ReadAsStreamAsync(ct);
            }

            await using (input)
            using (response)
            {
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    done += read;
                    var size = total ?? manifest.SizeBytes;
                    if (size > 0) progress?.Report(Math.Min(1, (double)done / size));
                }
            }
        }

        var actual = await UpdateManifest.ComputeSha256Async(target, ct);
        if (!string.Equals(actual, manifest.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(target);
            throw new InvalidDataException("The downloaded update failed its integrity check (SHA-256 mismatch) and was deleted.");
        }
        return target;
    }

    /// <summary>
    /// Starts installing a verified package and returns; the caller then closes HASA Student so its files can be
    /// replaced. A <c>.zip</c> is copied over the app folder by a small script that waits for this process to
    /// exit and then restarts the app; an <c>.exe</c>/<c>.msi</c> installer runs in its unattended mode.
    /// </summary>
    public static void StartInstall(string packagePath)
    {
        var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        switch (Path.GetExtension(packagePath).ToLowerInvariant())
        {
            case ".zip":
                var staging = Path.Combine(Path.GetDirectoryName(packagePath)!, "app");
                if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
                ZipFile.ExtractToDirectory(packagePath, staging);
                var root = FindAppRoot(staging)
                           ?? throw new InvalidDataException($"The update package has no {ExecutableName}.");
                var script = Path.Combine(Path.GetDirectoryName(packagePath)!, "apply-update.ps1");
                File.WriteAllText(script, ApplyScript);
                var log = Path.Combine(Path.GetDirectoryName(packagePath)!, "apply-update.log");
                Start("powershell.exe",
                    $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\" " +
                    $"-ProcessId {Environment.ProcessId} -Source \"{root}\" -Target \"{installDir}\" -Exe \"{ExecutableName}\" -Log \"{log}\"",
                    elevate: !CanWriteTo(installDir), hidden: true);
                break;
            case ".msi":
                Start("msiexec.exe", $"/i \"{packagePath}\" /passive /norestart", elevate: false, hidden: false);
                break;
            case ".exe":
                // Inno Setup's unattended switches (§17 packaging).
                Start(packagePath, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS", elevate: false, hidden: false);
                break;
            default:
                throw new InvalidDataException("Unknown update package type. Use .zip, .exe or .msi.");
        }
    }

    // Waits for HASA Student to close, copies the new files over the old ones (files the package doesn't
    // contain, such as toolchains, are kept), then starts the new version.
    private const string ApplyScript = """
        param([int]$ProcessId, [string]$Source, [string]$Target, [string]$Exe, [string]$Log)
        try { Wait-Process -Id $ProcessId -Timeout 60 -ErrorAction Stop } catch { }
        Start-Sleep -Milliseconds 500
        robocopy "$Source" "$Target" /E /R:5 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { "robocopy failed with exit code $LASTEXITCODE" | Out-File -FilePath $Log -Encoding utf8 }
        else { "updated $(Get-Date -Format o)" | Out-File -FilePath $Log -Encoding utf8 }
        Start-Process -FilePath (Join-Path $Target $Exe)
        """;

    private static void Start(string file, string arguments, bool elevate, bool hidden)
    {
        Process.Start(new ProcessStartInfo(file, arguments)
        {
            UseShellExecute = true,
            Verb = elevate ? "runas" : "",
            WindowStyle = hidden ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal,
        });
    }

    private static string? FindAppRoot(string staging) =>
        File.Exists(Path.Combine(staging, ExecutableName))
            ? staging
            : Directory.EnumerateFiles(staging, ExecutableName, SearchOption.AllDirectories)
                .Select(Path.GetDirectoryName).FirstOrDefault();

    /// <summary>
    /// Whether HASA Student can replace its own files (a per-user or dev copy). In Program Files it can't without an
    /// administrator, so lab PCs have HASA Guard install updates instead (§18.3).
    /// </summary>
    public static bool CanUpdateItself => CanWriteTo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));

    /// <summary>HASA Guard downloads only from http(s) feeds (never a share or a file path).</summary>
    public static bool IsWebFeed(string? feed) =>
        Uri.TryCreate(feed?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private static bool CanWriteTo(string directory)
    {
        try
        {
            var probe = Path.Combine(directory, $".hasa-write-test-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // ── Feed locations ─────────────────────────────────────────────────────────

    /// <summary>The manifest's location: the feed itself if it names a .json file, else <c>manifest.json</c> inside it.</summary>
    public static Uri ManifestLocation(string feed)
    {
        var uri = ToUri(feed);
        if (uri.AbsolutePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return uri;
        return new Uri(EnsureTrailingSlash(uri), UpdateManifest.FileName);
    }

    /// <summary>The package's location: a plain file name (see <see cref="UpdateSignature.IsSafePackageName"/>) in the manifest's folder.</summary>
    public static Uri PackageLocation(string feed, string package) =>
        UpdateSignature.IsSafePackageName(package)
            ? new Uri(ManifestLocation(feed), Uri.EscapeDataString(package))
            : throw new InvalidDataException($"\"{package}\" is not a package file name.");

    private static Uri ToUri(string feed) =>
        feed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || feed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? new Uri(feed)
            : new Uri(Path.GetFullPath(Environment.ExpandEnvironmentVariables(feed)));

    private static Uri EnsureTrailingSlash(Uri uri) =>
        uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");

    private static async Task<byte[]> ReadBytesAsync(Uri location, CancellationToken ct) =>
        location.IsFile ? await File.ReadAllBytesAsync(location.LocalPath, ct) : await Http.GetByteArrayAsync(location, ct);

    private static string Describe(Exception e) => e switch
    {
        FileNotFoundException or DirectoryNotFoundException => "No update information was found at the update source.",
        HttpRequestException { StatusCode: { } code } => $"The update server answered {(int)code} ({code}).",
        HttpRequestException => "Can't reach the update server.",
        TaskCanceledException => "The update server took too long to answer.",
        JsonException or FormatException => "The update information is damaged or in the wrong format.",
        UnauthorizedAccessException => "This computer isn't allowed to read the update source.",
        _ => e.Message,
    };

    private static Version ReadCurrentVersion()
    {
        var info = typeof(UpdateService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        try
        {
            return info is not null ? UpdateManifest.ParseVersion(info) : typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0);
        }
        catch (FormatException)
        {
            return typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0);
        }
    }
}
