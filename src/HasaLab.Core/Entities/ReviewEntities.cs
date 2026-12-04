using HasaLab.Core.Enums;

namespace HasaLab.Core.Entities;

// HASA Mentor evaluation and the Return Work workflow (§13.7, §13.8, §14.2.2).

public class Rubric
{
    public int RubricId { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Null = general (any module).</summary>
    public byte? Module { get; set; }

    public bool IsDefault { get; set; }

    /// <summary>Null for the built-in default rubrics.</summary>
    public int? CreatedBy { get; set; }

    public Teacher? Author { get; set; }
    public List<RubricCriterion> Criteria { get; set; } = [];
}

public class RubricCriterion
{
    public int CriterionId { get; set; }
    public int RubricId { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Sent to the AI as the criterion's definition.</summary>
    public string Description { get; set; } = "";

    public int MaxPoints { get; set; }
    public int SortOrder { get; set; }

    public Rubric Rubric { get; set; } = null!;
}

public class AiEvaluation
{
    public long AiEvaluationId { get; set; }
    public long SubmissionId { get; set; }
    public int RubricId { get; set; }
    public AiEvaluationStatus Status { get; set; }
    public AiProviderKind? Provider { get; set; }
    public string? ModelId { get; set; }
    public string? PromptVersion { get; set; }
    public decimal? QualityPoints { get; set; }
    public decimal? QualityMax { get; set; }
    public string? Summary { get; set; }
    public string? StrengthsJson { get; set; }
    public string? ImprovementsJson { get; set; }
    public string? RawResponse { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int? DurationMs { get; set; }
    public byte Attempts { get; set; }
    public DateTime QueuedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public Submission Submission { get; set; } = null!;
    public Rubric Rubric { get; set; } = null!;
    public List<AiCriterionScore> Scores { get; set; } = [];
    public List<AiLineComment> LineComments { get; set; } = [];
}

public class AiCriterionScore
{
    public long AiEvaluationId { get; set; }
    public int CriterionId { get; set; }
    public decimal Score { get; set; }
    public string? Justification { get; set; }

    public AiEvaluation Evaluation { get; set; } = null!;
    public RubricCriterion Criterion { get; set; } = null!;
}

public class AiLineComment
{
    public long AiLineCommentId { get; set; }
    public long AiEvaluationId { get; set; }
    public int StartLine { get; set; }
    public int EndLine { get; set; }
    public LineCommentSeverity Severity { get; set; }
    public string Comment { get; set; } = "";
    public bool IsTeacherAdded { get; set; }
    public bool IsHidden { get; set; }

    public AiEvaluation Evaluation { get; set; } = null!;
}

/// <summary>The "returned work" record: one per graded submission (§13.8).</summary>
public class SubmissionReview
{
    public long SubmissionId { get; set; }
    public int ReviewedBy { get; set; }
    public decimal CorrectnessScore { get; set; }
    public decimal? AiQualityScore { get; set; }
    public decimal? FinalQualityScore { get; set; }
    public decimal FinalScore { get; set; }
    public string? TeacherComment { get; set; }
    public ReviewStatus Status { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public DateTime? StudentViewedAt { get; set; }

    public Submission Submission { get; set; } = null!;
    public Teacher Reviewer { get; set; } = null!;
}

public class ClarificationRequest
{
    public int ClarificationRequestId { get; set; }
    public long SubmissionId { get; set; }
    public string StudentMessage { get; set; } = "";
    public string? TeacherReply { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RepliedAt { get; set; }

    public Submission Submission { get; set; } = null!;
}

/// <summary>Key/value settings. Secrets (e.g. an optional cloud AI key) are stored DPAPI-encrypted, Base64.</summary>
public class AppSetting
{
    public string Key { get; set; } = "";
    public string? Value { get; set; }
    public bool IsSecret { get; set; }
}
