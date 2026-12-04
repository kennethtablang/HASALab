using System.IO.Compression;
using System.Text;
using HasaLab.Core.Content;
using HasaLab.Core.Enums;

namespace HasaLab.Hub.Tests;

/// <summary>.hasa packages come from other people: reading them must be safe.</summary>
public class HasaArchiveTests
{
    private static MemoryStream Zip(params (string Path, string Text)[] files)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (path, text) in files)
            {
                using var entry = zip.CreateEntry(path).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        stream.Position = 0;
        return stream;
    }

    private const string Manifest = """{ "id": 900, "title": "Echo", "topic": "P1", "difficulty": "Easy", "languages": ["python"], "samples": ["01"] }""";

    [Fact]
    public void A_package_is_read_from_the_problem_bank_layout()
    {
        var package = HasaArchive.Read(Zip(
            ("problem.json", Manifest), ("statement.md", "Echo the line."),
            ("tests/01.in", "hi\r\n"), ("tests/01.out", "hi\n"), ("tests/02.in", "x\n"), ("tests/02.out", "x\n"),
            ("python/starter.py", "# start\n"), ("python/solution.py", "print(input())\n")));

        Assert.Equal((900, "Echo", "P1", DifficultyLevel.Easy, ""), (package.Id, package.Title, package.TopicCode, package.Difficulty, package.Directory));
        Assert.Equal(["hi\n", "x\n"], package.Tests.Select(t => t.Input));   // CRLF normalised
        Assert.Equal([true, false], package.Tests.Select(t => t.IsSample));
        var python = Assert.Single(package.Languages).Value;
        Assert.Equal(("# start\n", null, "print(input())\n"), (python.Starter, python.Harness, python.Solution));
    }

    [Fact]
    public void Write_then_read_gives_the_same_problem()
    {
        var original = HasaArchive.Read(Zip(("problem.json", Manifest), ("statement.md", "Echo."), ("tests/01.in", "a\n"), ("tests/01.out", "a\n"),
            ("python/starter.py", ""), ("python/solution.py", "print(input())\n")));
        using var file = new MemoryStream();
        HasaArchive.Write(original with { Tests = [.. original.Tests, new ProblemTest("x", "b\n", null, false, 3)] }, file);
        file.Position = 0;

        var copy = HasaArchive.Read(file);
        Assert.Equal(2, copy.Tests.Count);
        Assert.Equal(("b\n", null, false, 3), (copy.Tests[1].Input, copy.Tests[1].ExpectedOutput, copy.Tests[1].IsSample, copy.Tests[1].Weight));
        Assert.Equal(original.Languages[LanguageId.Python], copy.Languages[LanguageId.Python]);
    }

    [Fact]
    public void Files_outside_the_layout_and_unsafe_paths_are_never_extracted()
    {
        var marker = Path.Combine(Path.GetTempPath(), "hasa-escape-test.txt");
        File.Delete(marker);
        var package = HasaArchive.Read(Zip(
            ("problem.json", Manifest), ("statement.md", "Echo."), ("tests/01.in", "a\n"), ("tests/01.out", "a\n"),
            ("../hasa-escape-test.txt", "escaped"), ("python/../../hasa-escape-test.txt", "escaped"), ("run.bat", "calc")));
        Assert.Equal("Echo", package.Title);
        Assert.False(File.Exists(marker));
    }

    [Fact]
    public void Broken_packages_are_refused_with_a_reason()
    {
        Assert.Contains("isn't a valid zip", Assert.Throws<InvalidDataException>(() => HasaArchive.Read(new MemoryStream("not a zip"u8.ToArray()))).Message);
        Assert.Contains("has no problem.json", Assert.Throws<InvalidDataException>(() => HasaArchive.Read(Zip(("statement.md", "x")))).Message);
        Assert.Contains("can't be read", Assert.Throws<InvalidDataException>(() => HasaArchive.Read(Zip(("problem.json", "{ nope")))).Message);
    }
}
