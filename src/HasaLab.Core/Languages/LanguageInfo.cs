using HasaLab.Core.Enums;

namespace HasaLab.Core.Languages;

/// <summary>
/// Static facts about each supported language (§4). The editable copy lives in the Language table;
/// this catalog is the code-side default used by the judge and by apps that have no database.
/// </summary>
public sealed record LanguageInfo(
    LanguageId Id,
    string Name,
    string Slug,
    string SourceFileName,
    string FileExtension,
    double TimeMultiplier,
    bool IsCompiled)
{
    public static readonly LanguageInfo C          = new(LanguageId.C,          "C",          "c",          "main.c",    ".c",    1.0, true);
    public static readonly LanguageInfo Cpp        = new(LanguageId.Cpp,        "C++",        "cpp",        "main.cpp",  ".cpp",  1.0, true);
    public static readonly LanguageInfo CSharp     = new(LanguageId.CSharp,     "C#",         "csharp",     "main.cs",   ".cs",   1.5, true);
    public static readonly LanguageInfo Java       = new(LanguageId.Java,       "Java",       "java",       "Main.java", ".java", 2.0, true);
    public static readonly LanguageInfo Python     = new(LanguageId.Python,     "Python",     "python",     "main.py",   ".py",   3.0, false);
    public static readonly LanguageInfo Php        = new(LanguageId.Php,        "PHP",        "php",        "main.php",  ".php",  3.0, false);
    public static readonly LanguageInfo JavaScript = new(LanguageId.JavaScript, "JavaScript", "javascript", "main.js",   ".js",   2.0, false);

    public static IReadOnlyList<LanguageInfo> All { get; } = [C, Cpp, CSharp, Java, Python, Php, JavaScript];

    public static LanguageInfo Get(LanguageId id) =>
        All.FirstOrDefault(l => l.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown language.");

    public static LanguageInfo? FindByName(string name) =>
        All.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Folder/key name used in problem packages and curriculum files, e.g. <c>csharp</c>.</summary>
    public static LanguageInfo? FindBySlug(string slug) =>
        All.FirstOrDefault(l => string.Equals(l.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static LanguageInfo? FindByExtension(string extension) =>
        All.FirstOrDefault(l => string.Equals(l.FileExtension, extension, StringComparison.OrdinalIgnoreCase));

    /// <summary>Base time limit × language multiplier, so slower runtimes get a fair limit (§4).</summary>
    public int ScaleTimeLimit(int baseTimeLimitMs) => (int)Math.Ceiling(baseTimeLimitMs * TimeMultiplier);

    /// <summary>Bit for ActivityProblem.AllowedLanguagesMask (§14.2).</summary>
    public byte MaskBit => (byte)(1 << ((int)Id - 1));

    public override string ToString() => Name;
}
