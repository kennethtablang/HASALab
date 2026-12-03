using System.Security.Cryptography;
using System.Text.Json;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;

namespace HasaLab.Judge.Toolchains;

/// <summary>One language's entry in <c>toolchains.json</c> (§4.1). Paths are relative to the toolchains folder.</summary>
public sealed class ToolchainEntry
{
    public string? Version { get; init; }
    public string? Compile { get; init; }
    public string? CompileArgs { get; init; }
    public string? Run { get; init; }
    public string? RunArgs { get; init; }
    /// <summary>Relative executable path → expected lowercase SHA-256 hex.</summary>
    public Dictionary<string, string> Sha256 { get; init; } = [];
}

/// <summary>
/// Finds the bundled compilers (§4.1). HASA Judge never uses the system PATH: every executable is
/// resolved to an absolute path under the toolchains folder.
/// </summary>
public sealed class ToolchainLocator
{
    public const string ManifestFileName = "toolchains.json";
    public const string RootEnvironmentVariable = "HASA_TOOLCHAINS";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly Dictionary<string, ToolchainEntry> _entries;

    public ToolchainLocator(string rootDirectory, IReadOnlyDictionary<string, ToolchainEntry> entries)
    {
        RootDirectory = Path.GetFullPath(rootDirectory);
        _entries = new Dictionary<string, ToolchainEntry>(entries, StringComparer.OrdinalIgnoreCase);
    }

    public string RootDirectory { get; }

    /// <summary>
    /// Loads the manifest from <paramref name="rootDirectory"/>, or searches: the <c>HASA_TOOLCHAINS</c>
    /// environment variable, then <c>toolchains\</c> in the app folder and each parent folder
    /// (covers both the installed layout <c>HASA Lab\Student\..\toolchains</c> and a dev repo checkout).
    /// Returns an empty locator (no languages available) when nothing is found.
    /// </summary>
    public static ToolchainLocator Load(string? rootDirectory = null)
    {
        var root = rootDirectory ?? FindRoot();
        if (root is null) return new ToolchainLocator(AppContext.BaseDirectory, new Dictionary<string, ToolchainEntry>());

        var manifestPath = Path.Combine(root, ManifestFileName);
        var json = File.ReadAllText(manifestPath);
        var entries = JsonSerializer.Deserialize<Dictionary<string, ToolchainEntry>>(json, JsonOptions) ?? [];
        return new ToolchainLocator(root, entries);
    }

    private static string? FindRoot()
    {
        var fromEnv = Environment.GetEnvironmentVariable(RootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(Path.Combine(fromEnv, ManifestFileName)))
            return fromEnv;

        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "toolchains");
            if (File.Exists(Path.Combine(candidate, ManifestFileName))) return candidate;
        }
        return null;
    }

    public ToolchainEntry? GetEntry(LanguageId language) =>
        _entries.TryGetValue(LanguageInfo.Get(language).Name, out var e) ? e : null;

    /// <summary>Absolute path for a manifest-relative path (absolute paths are kept as-is).</summary>
    public string Resolve(string relativePath) =>
        Path.IsPathRooted(relativePath) ? relativePath : Path.GetFullPath(Path.Combine(RootDirectory, relativePath));

    public string? GetCompileExecutable(LanguageId language) =>
        GetEntry(language)?.Compile is { } p ? Resolve(p) : null;

    public string? GetRunExecutable(LanguageId language) =>
        GetEntry(language)?.Run is { } p ? Resolve(p) : null;

    /// <summary>
    /// Design rule 3 (§4.1): re-hash every executable listed in the manifest. Returns the paths whose
    /// hash is missing or does not match. An empty list means the toolchains are intact.
    /// </summary>
    public IReadOnlyList<string> VerifyIntegrity()
    {
        var failures = new List<string>();
        foreach (var (_, entry) in _entries)
        foreach (var (relative, expected) in entry.Sha256)
        {
            var path = Resolve(relative);
            if (!File.Exists(path)) { failures.Add(path); continue; }
            using var stream = File.OpenRead(path);
            var actual = Convert.ToHexStringLower(SHA256.HashData(stream));
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase)) failures.Add(path);
        }
        return failures;
    }
}
