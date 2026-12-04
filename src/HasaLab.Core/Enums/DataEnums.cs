namespace HasaLab.Core.Enums;

// Persisted as tinyint (§14.2). Values are stored in the database: never renumber.

/// <summary>AppUser.Role (§14.2.1).</summary>
public enum UserRole : byte
{
    Teacher = 1,
    Student = 2,
}

/// <summary>AppUser.Status (§3.2, §14.2.1).</summary>
public enum AccountStatus : byte
{
    Pending = 0,
    Active = 1,
    Locked = 2,
    Disabled = 3,
}

/// <summary>LabSession.Status (§14.2).</summary>
public enum LabSessionStatus : byte
{
    Pending = 0,
    Live = 1,
    Paused = 2,
    Ended = 3,
}

/// <summary>When the Privacy Shield blanks a solved problem (§10.1). Idle and Manual are add-ons configured separately.</summary>
public enum ShieldTrigger : byte
{
    OnAccepted = 0,
    OnSuccessfulRun = 1,
    OnSubmit = 2,
    Off = 3,
}

/// <summary>Violation.Type (§14.2).</summary>
public enum ViolationType : byte
{
    BlockedProcess = 1,
    FocusLost = 2,
    ExternalPaste = 3,
    HookBypass = 4,
    ConnectionLost = 5,
    GuardTamper = 6,
}

/// <summary>AiEvaluation.Status (§13.8).</summary>
public enum AiEvaluationStatus : byte
{
    Queued = 0,
    Running = 1,
    Drafted = 2,
    Deferred = 3,
    Failed = 4,
    NeedsManualReview = 5,
}

/// <summary>AiEvaluation.Provider. Local (the free AI, §13.7.3) is the default provider.</summary>
public enum AiProviderKind : byte
{
    Cloud = 1,
    Local = 2,
}

/// <summary>AiLineComment.Severity (§14.2.2).</summary>
public enum LineCommentSeverity : byte
{
    Info = 0,
    Suggestion = 1,
    Warning = 2,
}

/// <summary>SubmissionReview.Status (§13.8).</summary>
public enum ReviewStatus : byte
{
    Draft = 0,
    Approved = 1,
    Returned = 2,
}
