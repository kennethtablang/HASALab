using HasaLab.Core.Enums;

namespace HasaLab.Core.Entities;

// Activities, live sessions and everything recorded during them (§8, §14.2).

public class Activity
{
    public int ActivityId { get; set; }
    public int TeacherId { get; set; }
    public string Title { get; set; } = "";

    /// <summary>Null = untimed.</summary>
    public int? DurationMinutes { get; set; }

    public bool AllowExternalPaste { get; set; }
    public bool AllowAutoComplete { get; set; }
    public ShieldTrigger ShieldTrigger { get; set; } = ShieldTrigger.OnAccepted;
    public int? IdleShieldSeconds { get; set; }
    public bool StrictLockdown { get; set; }
    public DateTime CreatedAt { get; set; }

    public Teacher Teacher { get; set; } = null!;
    public List<ActivityProblem> Problems { get; set; } = [];
}

public class ActivityProblem
{
    public int ActivityId { get; set; }
    public int ProblemId { get; set; }
    public decimal Points { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Bit <c>1 &lt;&lt; (LanguageId - 1)</c> per allowed language; 0 = every language the problem offers.</summary>
    public byte AllowedLanguagesMask { get; set; }

    public int? RubricId { get; set; }
    public decimal CorrectnessWeight { get; set; } = 0.70m;
    public decimal QualityWeight { get; set; } = 0.30m;

    public Activity Activity { get; set; } = null!;
    public Problem Problem { get; set; } = null!;
    public Rubric? Rubric { get; set; }

    public bool AllowsLanguage(LanguageId language) =>
        AllowedLanguagesMask == 0 || (AllowedLanguagesMask & (1 << ((byte)language - 1))) != 0;

    public static byte MaskOf(params LanguageId[] languages) =>
        (byte)languages.Aggregate(0, (mask, l) => mask | (1 << ((byte)l - 1)));
}

public class LabSession
{
    public int LabSessionId { get; set; }
    public int ActivityId { get; set; }
    public int SectionId { get; set; }
    public string SessionPin { get; set; } = "";
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public LabSessionStatus Status { get; set; }

    /// <summary>FR-T-16: minutes the teacher added to the activity's time limit.</summary>
    public int ExtraMinutes { get; set; }

    /// <summary>FR-T-16: seconds spent paused (not counting a pause still running).</summary>
    public int PausedSeconds { get; set; }

    /// <summary>When the running pause began; null when not paused.</summary>
    public DateTime? PausedAt { get; set; }

    /// <summary>FR-S-14: when time ran out and students were told to submit their last code; cleared by an extension.</summary>
    public DateTime? TimeUpAt { get; set; }

    public Activity Activity { get; set; } = null!;
    public Section Section { get; set; } = null!;
    public List<SessionStudent> Students { get; set; } = [];
}

/// <summary>One student's seat in one session.</summary>
public class SessionStudent
{
    public int SessionStudentId { get; set; }
    public int LabSessionId { get; set; }
    public int StudentId { get; set; }
    public string? MachineName { get; set; }
    public string? IpAddress { get; set; }
    public DateTime JoinedAt { get; set; }
    public DateTime? LastHeartbeatAt { get; set; }

    /// <summary>Denormalized for the seat map.</summary>
    public decimal TotalScore { get; set; }

    /// <summary>FR-T-14: the teacher removed the student from this session; they can't rejoin until re-admitted.</summary>
    public bool IsRemoved { get; set; }

    public LabSession LabSession { get; set; } = null!;
    public Student Student { get; set; } = null!;
    public List<Submission> Submissions { get; set; } = [];
}

public class Submission
{
    public long SubmissionId { get; set; }
    public int SessionStudentId { get; set; }
    public int ProblemId { get; set; }
    public LanguageId LanguageId { get; set; }

    /// <summary>The student's code, or the blanks serialized as JSON for fill-in problems.</summary>
    public string SourceCode { get; set; } = "";

    /// <summary>Server time (NFR-09).</summary>
    public DateTime SubmittedAt { get; set; }

    public Verdict Verdict { get; set; }
    public decimal Score { get; set; }
    public string? CompileOutput { get; set; }
    public int MaxRuntimeMs { get; set; }

    public SessionStudent SessionStudent { get; set; } = null!;
    public Problem Problem { get; set; } = null!;
    public Language Language { get; set; } = null!;
    public List<SubmissionResult> Results { get; set; } = [];
}

public class SubmissionResult
{
    public long SubmissionId { get; set; }
    public int TestCaseId { get; set; }
    public Verdict Verdict { get; set; }
    public int RuntimeMs { get; set; }
    public int MemoryKb { get; set; }

    /// <summary>Truncated to 4000 characters; teacher-only for hidden cases.</summary>
    public string? ActualOutput { get; set; }

    public Submission Submission { get; set; } = null!;
    public TestCase TestCase { get; set; } = null!;
}

/// <summary>Code captured every 30 s if changed, for playback (§8).</summary>
public class CodeSnapshot
{
    public long CodeSnapshotId { get; set; }
    public int SessionStudentId { get; set; }
    public int ProblemId { get; set; }
    public LanguageId LanguageId { get; set; }
    public DateTime CapturedAt { get; set; }
    public string SourceCode { get; set; } = "";

    public SessionStudent SessionStudent { get; set; } = null!;
}

public class Violation
{
    public long ViolationId { get; set; }
    public int SessionStudentId { get; set; }
    public DateTime OccurredAt { get; set; }
    public ViolationType Type { get; set; }
    public string? Details { get; set; }

    public SessionStudent SessionStudent { get; set; } = null!;
}
