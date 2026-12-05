using HasaLab.Core.Content;
using HasaLab.Core.Enums;
using HasaLab.Core.Models;

namespace HasaLab.Student.Models;

public sealed record SampleCase(string Input, string ExpectedOutput, string? Explanation = null);

/// <summary>
/// What HASA Student knows about a problem: statement, sample tests, starter code and, for class-based
/// problems, the harness that drives the student's classes on a local Run (§13.4). Never hidden tests or the
/// reference solution (§15.2 ActivityLoaded).
/// </summary>
public sealed record ProblemModel(
    int Id,
    string Code,
    string Title,
    string StatementMarkdown,
    string TopicCode,
    string TopicTitle,
    byte ModuleId,
    DifficultyLevel Difficulty,
    IReadOnlyList<SampleCase> Samples,
    IReadOnlyDictionary<LanguageId, string> StarterCode,
    IReadOnlyDictionary<LanguageId, string>? Harnesses = null,
    CompareMode CompareMode = CompareMode.IgnoreTrailingWhitespace,
    int BaseTimeLimitMs = 1000,
    int MemoryLimitMb = 256,
    int SortOrder = 0,
    ProblemType Type = ProblemType.WriteProgram,
    IReadOnlyDictionary<LanguageId, string>? Templates = null,
    IReadOnlyDictionary<LanguageId, IReadOnlyDictionary<int, string>>? BlankHints = null)
{
    /// <summary>The lab's name and colour for the difficulty (FR-T-03a, sent by HASA Hub); null in practice.</summary>
    public string? LabDifficultyName { get; init; }
    public string? LabDifficultyColor { get; init; }

    public string DifficultyName => LabDifficultyName ?? Difficulties.Name(Difficulty);
    public string DifficultyColor => LabDifficultyColor ?? Difficulties.ColorHex(Difficulty);

    public bool UsesHarness => Harnesses is { Count: > 0 };

    /// <summary>The fill-in template for a language (§6.2), or null when the student writes the code.</summary>
    public string? TemplateFor(LanguageId language) =>
        Type == ProblemType.FillBlanks && Templates is not null && Templates.TryGetValue(language, out var t) ? t : null;

    public IReadOnlyDictionary<int, string>? BlankHintsFor(LanguageId language) =>
        BlankHints is not null && BlankHints.TryGetValue(language, out var h) ? h : null;

    /// <summary>A fill-in template with every blank empty: what the student starts from.</summary>
    public static string EmptyTemplate(string template) => HasaLab.Judge.Assembly.SourceAssembler.FillBlanks(template, new Dictionary<int, string>());

    public string? HarnessFor(LanguageId language) =>
        Harnesses is not null && Harnesses.TryGetValue(language, out var h) ? h : null;

    public IReadOnlyList<TestCaseSpec> SampleTests =>
        Samples.Select((s, i) => new TestCaseSpec(i + 1, s.Input, s.ExpectedOutput, CompareMode, IsSample: true)).ToList();

    /// <summary>The student's view of a bank problem: the reference solutions and hidden tests are left out.</summary>
    public static ProblemModel FromPackage(ProblemPackage p, Curriculum curriculum)
    {
        var topic = curriculum.FindTopic(p.TopicCode);
        var harnesses = p.Languages.Values
            .Where(l => l.Harness is not null)
            .ToDictionary(l => l.Language, l => l.Harness!);
        var templates = p.Type == ProblemType.FillBlanks
            ? p.Languages.Values.Where(l => l.Template is not null).ToDictionary(l => l.Language, l => l.Template!)
            : [];
        return new ProblemModel(
            Id: p.Id,
            Code: p.Id.ToString(),
            Title: p.Title,
            StatementMarkdown: p.StatementMarkdown,
            TopicCode: p.TopicCode,
            TopicTitle: topic?.Title ?? "",
            ModuleId: topic?.Module ?? 0,
            Difficulty: p.Difficulty,
            Samples: p.Samples.Select(t => new SampleCase(t.Input, t.ExpectedOutput ?? "")).ToList(),
            StarterCode: p.Languages.Values.ToDictionary(l => l.Language, l => templates.TryGetValue(l.Language, out var t) ? EmptyTemplate(t) : l.Starter),
            Harnesses: harnesses.Count > 0 ? harnesses : null,
            CompareMode: p.CompareMode,
            BaseTimeLimitMs: p.TimeLimitMs,
            MemoryLimitMb: p.MemoryLimitMb,
            Type: p.Type,
            Templates: templates.Count > 0 ? templates : null,
            BlankHints: p.Languages.Values.Where(l => l.Blanks is not null).ToDictionary(l => l.Language,
                l => (IReadOnlyDictionary<int, string>)l.Blanks!.Where(b => !string.IsNullOrWhiteSpace(b.Hint)).ToDictionary(b => b.No, b => b.Hint!)));
    }
}

public static class SessionProblems
{
    /// <summary>
    /// A live session's problem (§15.2 ActivityLoaded) in the shape the workspace uses. <paramref name="number"/> is its
    /// place in the activity (1, 2, 3…), shown where practice problems show their bank number.
    /// </summary>
    public static ProblemModel FromSession(HasaLab.Protocol.StudentProblem p, int number)
    {
        var harnesses = p.Languages.Where(l => l.Harness is not null).ToDictionary(l => l.Language, l => l.Harness!);
        var templates = p.Type == ProblemType.FillBlanks
            ? p.Languages.Where(l => l.Template is not null).ToDictionary(l => l.Language, l => l.Template!)
            : [];
        return new ProblemModel(
            Id: p.ProblemId,
            Code: number.ToString(),
            Title: p.Title,
            StatementMarkdown: p.StatementMarkdown,
            TopicCode: p.TopicCode,
            TopicTitle: p.TopicTitle,
            ModuleId: 0,
            Difficulty: p.Difficulty,
            Samples: p.Samples.Select(s => new SampleCase(s.Input, s.ExpectedOutput ?? "")).ToList(),
            StarterCode: p.Languages.ToDictionary(l => l.Language, l => templates.TryGetValue(l.Language, out var t) ? ProblemModel.EmptyTemplate(t) : l.StarterCode ?? ""),
            Harnesses: harnesses.Count > 0 ? harnesses : null,
            CompareMode: p.Samples.FirstOrDefault()?.CompareMode ?? CompareMode.IgnoreTrailingWhitespace,
            BaseTimeLimitMs: p.TimeLimitMs,
            MemoryLimitMb: p.MemoryLimitMb,
            SortOrder: number,
            Type: p.Type,
            Templates: templates.Count > 0 ? templates : null,
            BlankHints: p.Languages.Where(l => l.Blanks is { Count: > 0 }).ToDictionary(l => l.Language,
                l => (IReadOnlyDictionary<int, string>)l.Blanks!.ToDictionary(b => b.No, b => b.Hint)))
        {
            LabDifficultyName = string.IsNullOrWhiteSpace(p.DifficultyName) ? null : p.DifficultyName,
            LabDifficultyColor = Difficulties.IsColor(p.DifficultyColor) ? p.DifficultyColor : null,
        };
    }
}

/// <summary>Display settings for the eight difficulty levels (§6.5 defaults).</summary>
public static class Difficulties
{
    public static bool IsColor(string? hex) =>
        hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);

    public static string Name(DifficultyLevel d) => d switch
    {
        DifficultyLevel.SuperEasy => "Super Easy",
        DifficultyLevel.MidAverage => "Mid Average",
        DifficultyLevel.ExtraHard => "Extra Hard",
        DifficultyLevel.SuperHard => "Super Hard",
        _ => d.ToString(),
    };

    public static string ColorHex(DifficultyLevel d) => d switch
    {
        DifficultyLevel.SuperEasy => "#22C55E",
        DifficultyLevel.Easy => "#84CC16",
        DifficultyLevel.Mild => "#EAB308",
        DifficultyLevel.Average => "#F59E0B",
        DifficultyLevel.MidAverage => "#F97316",
        DifficultyLevel.Hard => "#EF4444",
        DifficultyLevel.ExtraHard => "#A855F7",
        _ => "#7C3AED",
    };
}

/// <summary>Built-in practice problem, used only when the problem bank (<c>content/</c>) can't be found.</summary>
public static class DemoProblems
{
    public static ProblemModel SumOfEvenNumbers { get; } = new(
        Id: 0,
        Code: "Demo",
        Title: "Sum of Even Numbers",
        StatementMarkdown: """
            Read an integer `N`, then `N` integers on the next line. Print the sum of the **even** ones.

            ## Example
            Input:
            ```
            5
            1 2 3 4 6
            ```
            Output:
            ```
            12
            ```
            2 + 4 + 6 = 12

            ## Constraints
            - 1 ≤ N ≤ 1000
            - −10⁶ ≤ each integer ≤ 10⁶
            """,
        TopicCode: "P6",
        TopicTitle: "Loops",
        ModuleId: 1,
        Difficulty: DifficultyLevel.Mild,
        Samples:
        [
            new("5\n1 2 3 4 6\n", "12"),
            new("3\n1 3 5\n", "0"),
            new("4\n-2 -4 7 10\n", "4"),
        ],
        StarterCode: new Dictionary<LanguageId, string>
        {
            [LanguageId.C] = "#include <stdio.h>\n\nint main(void) {\n    int n;\n    scanf(\"%d\", &n);\n    // TODO: read n integers and print the sum of the even ones\n\n    return 0;\n}\n",
            [LanguageId.Cpp] = "#include <iostream>\nusing namespace std;\n\nint main() {\n    int n;\n    cin >> n;\n    // TODO: read n integers and print the sum of the even ones\n\n    return 0;\n}\n",
            [LanguageId.CSharp] = "int n = int.Parse(Console.ReadLine()!);\nint[] numbers = Console.ReadLine()!\n    .Split(' ', StringSplitOptions.RemoveEmptyEntries)\n    .Select(int.Parse)\n    .ToArray();\n\n// TODO: print the sum of the even numbers\n",
            [LanguageId.Java] = "import java.util.Scanner;\n\npublic class Main {\n    public static void main(String[] args) {\n        Scanner sc = new Scanner(System.in);\n        int n = sc.nextInt();\n        // TODO: read n integers and print the sum of the even ones\n\n    }\n}\n",
            [LanguageId.Python] = "n = int(input())\nnumbers = list(map(int, input().split()))\n\n# TODO: print the sum of the even numbers\n",
            [LanguageId.Php] = "<?php\n$n = (int) trim(fgets(STDIN));\n$numbers = array_map('intval', preg_split('/\\s+/', trim(fgets(STDIN))));\n\n// TODO: print the sum of the even numbers\n",
            [LanguageId.JavaScript] = "const lines = require('fs').readFileSync(0, 'utf8').trim().split('\\n');\nconst n = Number(lines[0]);\nconst numbers = lines[1].trim().split(/\\s+/).map(Number);\n\n// TODO: print the sum of the even numbers\n",
        });
}
