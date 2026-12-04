using System.Text.Json;
using System.Text.Json.Serialization;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Core.Models;

namespace HasaLab.Core.Content;

internal static class ContentJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
    };
}

/// <summary>Per-language content of a problem (§14.2 ProblemLanguage).</summary>
/// <param name="Starter">Code the student starts from.</param>
/// <param name="Harness">Hidden driver appended after the student's code (§13.4); null for full programs.</param>
/// <param name="Solution">
/// Reference solution used to validate the problem (FR-T-06). Teacher PC only. For a fill-in-the-blank problem it is the
/// template with every blank filled in, so the reference answers can be read back from it.
/// </param>
/// <param name="Template">Fill-in-the-blank template with <c>{{blank:n}}</c> markers (§6.2); null for other problem types.</param>
/// <param name="Blanks">Optional per-blank answer rules and hints for <paramref name="Template"/>.</param>
public sealed record ProblemLanguageContent(
    LanguageId Language, string Starter, string? Harness, string? Solution,
    string? Template = null, IReadOnlyList<BlankSpec>? Blanks = null);

/// <summary>
/// One blank of a fill-in template (§6.2, §14.2 Blank): an optional accepted-answer rule (checked before the tests run;
/// failing it gives Blank Rule Failed) and an optional hint students see.
/// </summary>
public sealed record BlankSpec(int No, BlankMatchMode Match = BlankMatchMode.None, string? Pattern = null, string? Hint = null);

public sealed record ProblemTest(string Name, string Input, string? ExpectedOutput, bool IsSample, int Weight);

/// <summary>
/// A problem as stored in the problem bank: a folder (a <c>.hasa</c> package, FR-T-08) holding
/// <c>problem.json</c>, <c>statement.md</c>, <c>tests/NN.in|.out</c> and one folder per language with
/// <c>starter</c>, <c>harness</c> and <c>solution</c> files.
/// </summary>
public sealed record ProblemPackage(
    int Id,
    string Slug,
    string Title,
    string TopicCode,
    DifficultyLevel Difficulty,
    byte BloomLevel,
    ProblemType Type,
    int TimeLimitMs,
    int MemoryLimitMb,
    CompareMode CompareMode,
    string StatementMarkdown,
    IReadOnlyList<ProblemTest> Tests,
    IReadOnlyDictionary<LanguageId, ProblemLanguageContent> Languages,
    string Directory)
{
    public IEnumerable<ProblemTest> Samples => Tests.Where(t => t.IsSample);

    /// <summary>Whether students write classes that a hidden harness drives (§13.4) rather than a whole program.</summary>
    public bool UsesHarness => Languages.Values.Any(l => l.Harness is not null);

    /// <summary>Test cases in the judge's form. Tests without an expected output are run-only.</summary>
    public IReadOnlyList<TestCaseSpec> ToTestSpecs(bool samplesOnly) => Tests
        .Where(t => !samplesOnly || t.IsSample)
        .Select((t, i) => new TestCaseSpec(i + 1, t.Input, t.ExpectedOutput, CompareMode, Weight: t.Weight, IsSample: t.IsSample))
        .ToList();
}

/// <summary>Shape of <c>problem.json</c>.</summary>
internal sealed record ProblemManifest(
    int Id,
    string Title,
    string Topic,
    DifficultyLevel Difficulty,
    byte Bloom = 3,
    ProblemType Type = ProblemType.WriteProgram,
    int TimeLimitMs = 0,
    int MemoryLimitMb = 256,
    CompareMode CompareMode = CompareMode.IgnoreTrailingWhitespace,
    string[]? Languages = null,
    string[]? Samples = null,
    Dictionary<string, int>? Weights = null);

public static class ProblemPackageLoader
{
    public const string ManifestFileName = "problem.json";

    /// <summary>Per-language answer rules and hints of a fill-in template: <c>&lt;language&gt;/blanks.json</c>.</summary>
    public const string BlanksFileName = "blanks.json";

    /// <summary>Default base time limits per difficulty (§6.5), used when problem.json has none.</summary>
    public static int DefaultTimeLimitMs(DifficultyLevel d) => d switch
    {
        <= DifficultyLevel.Mild => 1000,
        <= DifficultyLevel.MidAverage => 1500,
        <= DifficultyLevel.ExtraHard => 2000,
        _ => 3000,
    };

    /// <param name="defaultStarters">Starter per language for problems that don't ship one (full-program problems).</param>
    public static ProblemPackage Load(string directory, IReadOnlyDictionary<LanguageId, string>? defaultStarters = null)
    {
        var manifestPath = Path.Combine(directory, ManifestFileName);
        var m = JsonSerializer.Deserialize<ProblemManifest>(File.ReadAllText(manifestPath), ContentJson.Options)
                ?? throw new InvalidDataException($"{manifestPath} is empty.");

        var statementPath = Path.Combine(directory, "statement.md");
        var statement = File.Exists(statementPath) ? File.ReadAllText(statementPath) : "";

        var samples = new HashSet<string>(m.Samples ?? [], StringComparer.OrdinalIgnoreCase);
        var testsDir = Path.Combine(directory, "tests");
        var tests = System.IO.Directory.Exists(testsDir)
            ? System.IO.Directory.EnumerateFiles(testsDir, "*.in")
                .OrderBy(p => p, StringComparer.Ordinal)
                .Select(input =>
                {
                    var name = Path.GetFileNameWithoutExtension(input);
                    var output = Path.ChangeExtension(input, ".out");
                    return new ProblemTest(
                        name,
                        Normalize(File.ReadAllText(input)),
                        File.Exists(output) ? Normalize(File.ReadAllText(output)) : null,
                        samples.Contains(name),
                        m.Weights is not null && m.Weights.TryGetValue(name, out var w) ? w : 1);
                })
                .ToList()
            : [];

        var languageSlugs = m.Languages ?? LanguageInfo.All.Select(l => l.Slug).ToArray();
        var fillIn = m.Type == ProblemType.FillBlanks;
        var languages = new Dictionary<LanguageId, ProblemLanguageContent>();
        foreach (var slug in languageSlugs)
        {
            var info = LanguageInfo.FindBySlug(slug)
                       ?? throw new InvalidDataException($"{manifestPath}: unknown language '{slug}'.");
            var dir = Path.Combine(directory, info.Slug);
            // Fill-in problems start from their template, never from the default "write a whole program" starter.
            var starter = ReadOptional(dir, "starter", info)
                          ?? (!fillIn && defaultStarters is not null && defaultStarters.TryGetValue(info.Id, out var d) ? d : "");
            var blanksPath = Path.Combine(dir, BlanksFileName);
            var blanks = File.Exists(blanksPath)
                ? JsonSerializer.Deserialize<List<BlankSpec>>(File.ReadAllText(blanksPath), ContentJson.Options)
                : null;
            languages[info.Id] = new ProblemLanguageContent(
                info.Id, starter, ReadOptional(dir, "harness", info), ReadOptional(dir, "solution", info),
                ReadOptional(dir, "template", info), blanks is { Count: > 0 } ? blanks : null);
        }

        return new ProblemPackage(
            m.Id,
            Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)),
            m.Title,
            m.Topic,
            m.Difficulty,
            m.Bloom,
            m.Type,
            m.TimeLimitMs > 0 ? m.TimeLimitMs : DefaultTimeLimitMs(m.Difficulty),
            m.MemoryLimitMb,
            m.CompareMode,
            statement,
            tests,
            languages,
            directory);
    }

    private static string? ReadOptional(string dir, string kind, LanguageInfo info)
    {
        var path = Path.Combine(dir, kind + info.FileExtension);
        return File.Exists(path) ? Normalize(File.ReadAllText(path)) : null;
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n");
}

/// <summary>
/// The problem bank on disk: <c>content/curriculum.json</c>, <c>content/starters/starter.*</c> (default
/// starters) and <c>content/problems/*/</c>.
/// </summary>
public sealed class ProblemBank
{
    public const string RootEnvironmentVariable = "HASA_CONTENT";

    private ProblemBank(string root, Curriculum curriculum, IReadOnlyList<ProblemPackage> problems)
    {
        RootDirectory = root;
        Curriculum = curriculum;
        Problems = problems;
    }

    public string RootDirectory { get; }
    public Curriculum Curriculum { get; }
    public IReadOnlyList<ProblemPackage> Problems { get; }

    public static ProblemBank Load(string root)
    {
        var curriculum = Curriculum.Load(Path.Combine(root, "curriculum.json"));
        var starters = LoadDefaultStarters(Path.Combine(root, "starters"));
        var problemsDir = Path.Combine(root, "problems");
        var problems = System.IO.Directory.Exists(problemsDir)
            ? System.IO.Directory.EnumerateDirectories(problemsDir)
                .Where(d => File.Exists(Path.Combine(d, ProblemPackageLoader.ManifestFileName)))
                .Select(d => ProblemPackageLoader.Load(d, starters))
                .OrderBy(p => p.Id)
                .ToList()
            : [];
        return new ProblemBank(root, curriculum, problems);
    }

    /// <summary>Finds <c>content/</c> via HASA_CONTENT or by walking up from the app folder; null if absent.</summary>
    public static string? FindRoot()
    {
        var fromEnv = Environment.GetEnvironmentVariable(RootEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(Path.Combine(fromEnv, "curriculum.json"))) return fromEnv;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "content");
            if (File.Exists(Path.Combine(candidate, "curriculum.json"))) return candidate;
        }
        return null;
    }

    private static Dictionary<LanguageId, string> LoadDefaultStarters(string dir)
    {
        var result = new Dictionary<LanguageId, string>();
        foreach (var info in LanguageInfo.All)
        {
            var path = Path.Combine(dir, "starter" + info.FileExtension);
            if (File.Exists(path)) result[info.Id] = File.ReadAllText(path).Replace("\r\n", "\n");
        }
        return result;
    }
}
