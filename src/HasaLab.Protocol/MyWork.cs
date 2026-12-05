using HasaLab.Core.Enums;

namespace HasaLab.Protocol;

/// <summary>
/// My Work (§13.8, §15.4, FR-S-18–20): work the teacher has reviewed and returned. Plain HTTP with the student's token,
/// because it's used in Home mode. Only returned work of the signed-in student is ever served.
/// </summary>
public static class MyWorkRoutes
{
    public const string List = "api/mywork";
    public static string Detail(long submissionId) => $"api/mywork/{submissionId}";
    public static string Clarify(long submissionId) => $"api/mywork/{submissionId}/clarify";
}

/// <param name="IsNew">Returned and not opened yet (the unread badge).</param>
/// <param name="HasNewReply">The teacher answered a clarification request the student hasn't read yet.</param>
public sealed record MyWorkProblem(long SubmissionId, int ProblemId, string ProblemTitle, LanguageId Language, Verdict Verdict,
    decimal FinalScore, decimal MaxScore, DateTimeOffset ReturnedAt, bool IsNew, bool HasNewReply);

public sealed record MyWorkActivity(int LabSessionId, string ActivityTitle, string SectionCode, DateTimeOffset SessionDate,
    decimal Total, decimal Max, IReadOnlyList<MyWorkProblem> Problems);

public sealed record MyWorkCriterion(string Name, decimal Score, int Max, string? Justification);

public sealed record MyWorkImprovement(string Title, string Explanation, int? Line, string? Example);

public sealed record MyWorkLineComment(int StartLine, int EndLine, LineCommentSeverity Severity, string Comment, bool ByTeacher);

public sealed record MyWorkClarification(int ClarificationId, string Message, DateTimeOffset SentAt, string? Reply, DateTimeOffset? RepliedAt);

/// <summary>
/// One returned problem. With code quality graded, the score is
/// <c>correctness (tests) × weight + quality (rubric) × (1 − weight)</c> of the problem's points (§13.7.2); otherwise
/// the tests alone. Hidden tests in <see cref="Tests"/> are pass/fail only.
/// </summary>
/// <param name="AiAssisted">Feedback was drafted by HASA Mentor (and reviewed by the teacher).</param>
public sealed record MyWorkDetail(
    long SubmissionId,
    string ActivityTitle,
    string ProblemTitle,
    LanguageId Language,
    string Code,
    decimal CorrectnessPoints,
    decimal CorrectnessMax,
    decimal? QualityPoints,
    decimal? QualityMax,
    decimal FinalScore,
    decimal MaxScore,
    IReadOnlyList<MyWorkCriterion> Criteria,
    string? Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<MyWorkImprovement> Improvements,
    IReadOnlyList<MyWorkLineComment> LineComments,
    string? TeacherComment,
    bool AiAssisted,
    VerdictReport? Tests,
    IReadOnlyList<MyWorkClarification> Clarifications,
    bool CanAskClarification);

public sealed record ClarifyRequest(string Message);

/// <summary>Pushed when the teacher returns work (§15.4 <c>WorkReturned</c>): "New feedback available".</summary>
public sealed record WorkReturnedNotice(int LabSessionId, string ActivityTitle, int ProblemCount);

public static class ClarificationLimits
{
    public const int MaxMessageChars = 1000;
    public const int MaxPerSubmission = 5;
}
