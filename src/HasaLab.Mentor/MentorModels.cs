namespace HasaLab.Mentor;

public enum IssueSeverity { Error, Warning, Hint }

/// <summary>One place in the student's code that HASA Mentor points at.</summary>
/// <param name="Line">1-based line in the student's own code.</param>
/// <param name="EndLine">Last line of the issue (equal to <paramref name="Line"/> for a single line).</param>
public sealed record CodeIssue(int Line, int EndLine, IssueSeverity Severity, string Title, string Explanation, string Hint);

/// <summary>What HASA Mentor found. <see cref="Provider"/> says which model wrote it.</summary>
public sealed record MentorReview(string Summary, IReadOnlyList<CodeIssue> Issues, string Provider);

/// <summary>How one test case went in the student's latest run.</summary>
public sealed record MentorTestOutcome(string Name, string Verdict, string Input, string? Expected, string Actual, string ErrorOutput);

/// <summary>
/// Everything the mentor sees. It holds no names, student numbers or emails (NFR-14): only the
/// problem, the code and the run results.
/// </summary>
/// <param name="UsesHarness">The student writes classes/functions that a hidden test program drives (§13.4).</param>
/// <param name="FeedbackLanguage">English, Filipino or Taglish (FR-T-29).</param>
public sealed record MentorRequest(
    string ProblemTitle,
    string ProblemStatement,
    string Difficulty,
    string LanguageName,
    string StudentCode,
    bool UsesHarness,
    string? CompileOutput,
    IReadOnlyList<MentorTestOutcome> Tests,
    string FeedbackLanguage = "English");

/// <summary>An AI provider that can review a student's code (cloud, local, or a router over both).</summary>
public interface ICodeMentor
{
    /// <summary>Short name shown to the student, e.g. "Claude (cloud)".</summary>
    string Name { get; }

    Task<MentorReview> ReviewAsync(MentorRequest request, CancellationToken ct = default);
}

/// <summary>No provider could answer; the message is safe to show to the student.</summary>
public sealed class MentorUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
