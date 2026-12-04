using System.IO.Compression;
using System.Text;
using System.Text.Json;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;

namespace HasaLab.Core.Content;

/// <summary>
/// A <c>.hasa</c> package (FR-T-08): one problem, zipped in the same layout as a problem-bank folder
/// (<c>problem.json</c>, <c>statement.md</c>, <c>tests/NN.in|.out</c>, <c>&lt;language&gt;/starter|harness|solution|template.*</c>
/// and <c>&lt;language&gt;/blanks.json</c>),
/// so a package can also be unzipped straight into <c>content/problems/</c>.
/// </summary>
/// <remarks>
/// Packages come from other people, so reading is defensive: entry count and total size are capped, every path must
/// stay inside the package (no <c>..</c>, no absolute paths), and only the files the layout defines are extracted.
/// </remarks>
public static class HasaArchive
{
    public const string Extension = ".hasa";
    public const int MaxEntries = 2000;
    public const long MaxUncompressedBytes = 64L * 1024 * 1024;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Writes <paramref name="package"/> as a <c>.hasa</c> zip. Test files are named 01, 02… in order.</summary>
    public static void Write(ProblemPackage package, Stream output)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var digits = Math.Max(2, package.Tests.Count.ToString().Length);
        var names = package.Tests.Select((_, i) => (i + 1).ToString().PadLeft(digits, '0')).ToList();

        var manifest = new ProblemManifest(
            package.Id,
            package.Title,
            package.TopicCode,
            package.Difficulty,
            package.BloomLevel,
            package.Type,
            package.TimeLimitMs,
            package.MemoryLimitMb,
            package.CompareMode,
            [.. package.Languages.Keys.Order().Select(l => LanguageInfo.Get(l).Slug)],
            [.. package.Tests.Select((t, i) => (t, i)).Where(x => x.t.IsSample).Select(x => names[x.i])],
            package.Tests.Any(t => t.Weight != 1)
                ? package.Tests.Select((t, i) => (t, i)).ToDictionary(x => names[x.i], x => x.t.Weight)
                : null);
        Add(zip, ProblemPackageLoader.ManifestFileName, JsonSerializer.Serialize(manifest, ContentJson.Options));
        Add(zip, "statement.md", package.StatementMarkdown);

        for (var i = 0; i < package.Tests.Count; i++)
        {
            Add(zip, $"tests/{names[i]}.in", package.Tests[i].Input);
            if (package.Tests[i].ExpectedOutput is { } expected) Add(zip, $"tests/{names[i]}.out", expected);
        }

        foreach (var content in package.Languages.Values.OrderBy(l => l.Language))
        {
            var info = LanguageInfo.Get(content.Language);
            Add(zip, $"{info.Slug}/starter{info.FileExtension}", content.Starter);
            if (content.Harness is not null) Add(zip, $"{info.Slug}/harness{info.FileExtension}", content.Harness);
            if (content.Solution is not null) Add(zip, $"{info.Slug}/solution{info.FileExtension}", content.Solution);
            if (content.Template is not null) Add(zip, $"{info.Slug}/template{info.FileExtension}", content.Template);
            if (content.Blanks is { Count: > 0 } blanks)
                Add(zip, $"{info.Slug}/{ProblemPackageLoader.BlanksFileName}", JsonSerializer.Serialize(blanks, ContentJson.Options));
        }
    }

    /// <summary>
    /// Reads a <c>.hasa</c> package. The returned package's <see cref="ProblemPackage.Directory"/> is empty: the files
    /// were read from a temporary folder that no longer exists.
    /// </summary>
    /// <exception cref="InvalidDataException">The file isn't a valid package; the message says why, for the teacher.</exception>
    public static ProblemPackage Read(Stream input)
    {
        var temp = Path.Combine(Path.GetTempPath(), "hasa-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            ExtractSafely(input, temp);
            if (!File.Exists(Path.Combine(temp, ProblemPackageLoader.ManifestFileName)))
                throw new InvalidDataException($"This isn't a HASA problem package: it has no {ProblemPackageLoader.ManifestFileName}.");
            try
            {
                return ProblemPackageLoader.Load(temp) with { Directory = "", Slug = "" };
            }
            catch (JsonException e)
            {
                throw new InvalidDataException($"This package's {ProblemPackageLoader.ManifestFileName} or {ProblemPackageLoader.BlanksFileName} can't be read: {e.Message}", e);
            }
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); }
            catch (IOException) { /* best effort: it's in %TEMP% */ }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void ExtractSafely(Stream input, string root)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException e)
        {
            throw new InvalidDataException("This file isn't a HASA problem package (it isn't a valid zip file).", e);
        }

        using (zip)
        {
            if (zip.Entries.Count > MaxEntries) throw new InvalidDataException($"This package has too many files (more than {MaxEntries}).");
            long total = 0;
            var fullRoot = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName.EndsWith('/')) continue;   // folder entry
                if (!IsLayoutFile(entry.FullName)) continue;    // ignore anything the layout doesn't define

                var target = Path.GetFullPath(Path.Combine(root, entry.FullName));
                if (!target.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"This package contains an unsafe path ({entry.FullName}).");

                total += entry.Length;
                if (total > MaxUncompressedBytes)
                    throw new InvalidDataException($"This package is too large (over {MaxUncompressedBytes / (1024 * 1024)} MB unpacked).");

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var source = entry.Open();
                using var destination = File.Create(target);
                // Copy with a hard limit: the size in the zip header can lie.
                var buffer = new byte[81920];
                long written = 0;
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    written += read;
                    if (written > entry.Length || total - entry.Length + written > MaxUncompressedBytes)
                        throw new InvalidDataException("This package is damaged (a file is larger than the package says).");
                    destination.Write(buffer, 0, read);
                }
            }
        }
    }

    /// <summary>Only <c>problem.json</c>, <c>statement.md</c>, <c>tests/*.in|.out</c>, <c>&lt;slug&gt;/starter|harness|solution|template.ext</c> and <c>&lt;slug&gt;/blanks.json</c>.</summary>
    private static bool IsLayoutFile(string path)
    {
        var parts = path.Replace('\\', '/').Split('/');
        if (parts.Any(p => p is "" or "." or "..")) return false;
        if (parts.Length == 1) return parts[0] is ProblemPackageLoader.ManifestFileName or "statement.md";
        if (parts.Length != 2) return false;
        if (parts[0] == "tests") return parts[1].EndsWith(".in", StringComparison.Ordinal) || parts[1].EndsWith(".out", StringComparison.Ordinal);
        var language = LanguageInfo.FindBySlug(parts[0]);
        return language is not null
               && parts[1] is var file
               && (file == "starter" + language.FileExtension || file == "harness" + language.FileExtension || file == "solution" + language.FileExtension
                   || file == "template" + language.FileExtension || file == ProblemPackageLoader.BlanksFileName);
    }

    private static void Add(ZipArchive zip, string path, string text)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var bytes = Utf8.GetBytes(text.Replace("\r\n", "\n"));
        stream.Write(bytes, 0, bytes.Length);
    }
}
