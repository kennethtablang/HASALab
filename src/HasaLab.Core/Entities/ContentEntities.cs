using HasaLab.Core.Enums;

namespace HasaLab.Core.Entities;

// The problem bank (§6, §14.2): languages, topics, difficulty levels, problems and their tests.

/// <summary>Editable language settings (§14.2). The code-side defaults are in <c>LanguageInfo</c>.</summary>
public class Language
{
    public LanguageId LanguageId { get; set; }
    public string Name { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? CompileCommand { get; set; }
    public string RunCommand { get; set; } = "";
    public decimal TimeMultiplier { get; set; }
    public string SyntaxDefinition { get; set; } = "";
}

/// <summary>
/// A curriculum topic (§5). <see cref="LanguageId"/> is null for language-independent topics (procedural, OOP,
/// event-driven) and set for language-track topics (e.g. CS8 · LINQ belongs to C#).
/// </summary>
public class Topic
{
    public int TopicId { get; set; }
    public byte Module { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public LanguageId? LanguageId { get; set; }
    public int SortOrder { get; set; }

    public Language? Language { get; set; }
    public List<Problem> Problems { get; set; } = [];
}

/// <summary>The eight difficulty levels (§6.5), with their editable display settings.</summary>
public class Difficulty
{
    public DifficultyLevel DifficultyId { get; set; }
    public string Name { get; set; } = "";
    public string ColorHex { get; set; } = "";
    public decimal DefaultPoints { get; set; }
    public int DefaultTimeLimitMs { get; set; }
    public string? Description { get; set; }
}

public class Problem
{
    public int ProblemId { get; set; }

    /// <summary>
    /// The problem-bank folder name (e.g. <c>213-media-library-casting</c>) for problems imported from
    /// <c>content/</c>, so re-importing updates them instead of duplicating them. Null for teacher-made problems.
    /// </summary>
    public string? ExternalKey { get; set; }

    public int TopicId { get; set; }
    public string Title { get; set; } = "";
    public string StatementMarkdown { get; set; } = "";
    public ProblemType ProblemType { get; set; } = ProblemType.WriteProgram;
    public DifficultyLevel DifficultyId { get; set; }
    public byte BloomLevel { get; set; } = 3;
    public int TimeLimitMs { get; set; }
    public int MemoryLimitMb { get; set; } = 256;
    public bool IsPublished { get; set; }

    /// <summary>The author; null for problems from the bundled problem bank.</summary>
    public int? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Topic Topic { get; set; } = null!;
    public Difficulty Difficulty { get; set; } = null!;
    public Teacher? Author { get; set; }
    public List<ProblemLanguage> Languages { get; set; } = [];
    public List<TestCase> TestCases { get; set; } = [];
}

/// <summary>Per-language content of a problem. Harness and reference solution are hidden from students (§15.2).</summary>
public class ProblemLanguage
{
    public int ProblemId { get; set; }
    public LanguageId LanguageId { get; set; }
    public string? StarterCode { get; set; }
    public string? Template { get; set; }
    public string? HarnessCode { get; set; }
    public string? ReferenceSolution { get; set; }

    public Problem Problem { get; set; } = null!;
    public Language Language { get; set; } = null!;
    public List<Blank> Blanks { get; set; } = [];
}

/// <summary>A fill-in blank (§6.2) matching <c>{{blank:n}}</c> in <see cref="ProblemLanguage.Template"/>.</summary>
public class Blank
{
    public int BlankId { get; set; }
    public int ProblemId { get; set; }
    public LanguageId LanguageId { get; set; }
    public int BlankNo { get; set; }
    public BlankMatchMode MatchMode { get; set; }
    public string? AcceptedPattern { get; set; }
    public string? Hint { get; set; }

    public ProblemLanguage ProblemLanguage { get; set; } = null!;
}

/// <summary>Language-independent I/O. Samples are sent to students; hidden tests never leave the teacher PC.</summary>
public class TestCase
{
    public int TestCaseId { get; set; }
    public int ProblemId { get; set; }
    public string? Name { get; set; }
    public string Input { get; set; } = "";

    /// <summary>Null for run-only cases (e.g. a harness that prints its own checks).</summary>
    public string? ExpectedOutput { get; set; }

    public bool IsSample { get; set; }
    public int Weight { get; set; } = 1;
    public CompareMode CompareMode { get; set; } = CompareMode.IgnoreTrailingWhitespace;
    public double? FloatEpsilon { get; set; }
    public int SortOrder { get; set; }

    public Problem Problem { get; set; } = null!;
}
