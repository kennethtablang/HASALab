using HasaLab.Core.Enums;

namespace HasaLab.Protocol;

/// <summary>SignalR contract (§15). Endpoint <c>http://{teacher-ip}:5080/hubs/lab</c>; every call needs the JWT.</summary>
public static class LabHubRoutes
{
    public const int HttpPort = 5080;
    public const string Hub = "/hubs/lab";
    public const int ProtocolVersion = 1;
}

/// <summary>Methods a student calls on the Hub (§15.1). Hub methods throw <c>HubException</c> with a user-safe message.</summary>
public interface ILabHubServer
{
    /// <summary>Announce this PC (before joining a session).</summary>
    Task Register(string machineName, string appVersion);

    /// <summary>Join the live session with this PIN. The student comes from the JWT; they must be in the session's section.</summary>
    Task<JoinSessionResult> JoinSession(string sessionPin);

    /// <summary>Every 5 s while in a session.</summary>
    Task Heartbeat(DateTimeOffset timestamp, int? activeProblemId);

    /// <summary>
    /// FR-S-09: queues the code for official judging (hidden tests too). The verdict arrives later as
    /// <see cref="ILabHubClient.VerdictReady"/>. One submission per student is judged at a time.
    /// </summary>
    Task<SubmitReceipt> Submit(SubmitRequest request);

    /// <summary>The verdict of one of the caller's own submissions; null while it is still being judged.</summary>
    Task<VerdictReport?> GetSubmission(long submissionId);

    /// <summary>
    /// FR-S-14 / FR-T-14 / FR-T-17: the student's last code for each problem they worked on, sent when the Hub asks with
    /// <see cref="ILabHubClient.ForceSubmit"/> (time is up, the teacher forced it, or the session is ending). At most one
    /// per problem; code identical to the problem's latest submission is skipped. Accepted for a short while after time
    /// runs out or the session ends, and not limited to one submission in the queue.
    /// </summary>
    Task<IReadOnlyList<SubmitReceipt>> SubmitFinal(IReadOnlyList<SubmitRequest> requests);

    /// <summary>FR-T-12: the code on the student's screen, debounced (1.5 s), for the teacher's live view. Never sent to anyone else.</summary>
    Task CodeChanged(CodeUpdate update);

    /// <summary>FR-T-12: mirrors a local Run's result to the teacher.</summary>
    Task RunCompleted(RunMirror run);

    /// <summary>FR-T-15: something the session's policies don't allow (e.g. pasting text copied outside HASA Student).</summary>
    Task ReportViolation(ViolationType type, string? details);

    /// <summary>FR-S-03 / §9: whether this PC is locked down, so the teacher can see unprotected PCs.</summary>
    Task LockdownChanged(LockdownStatus status);
}

/// <summary>Methods the Hub calls on HASA Student (§15.2).</summary>
public interface ILabHubClient
{
    Task SessionStarted(SessionInfo session);
    Task ActivityLoaded(IReadOnlyList<StudentProblem> problems);
    Task LockScreen(string? message);
    Task UnlockScreen();
    Task Broadcast(string message, BroadcastSeverity severity);
    /// <summary>FR-T-16: the timer was paused, resumed or extended.</summary>
    Task TimerUpdated(SessionTimer timer);

    /// <summary>FR-T-14 / §10.2: the teacher lifts the Privacy Shield from one problem, or from every problem when null.</summary>
    Task RevealProblem(int? problemId);

    /// <summary>FR-T-18 Emergency Release All: drop the lockdown now (the session itself goes on if there is one).</summary>
    Task ReleaseLockdown(string reason);

    /// <summary>FR-S-14 / FR-T-14: send your last code now (<see cref="ILabHubServer.SubmitFinal"/>). <paramref name="reason"/> is shown to the student.</summary>
    Task ForceSubmit(string reason);
    Task SessionEnded(string summary);

    /// <summary>This account signed in on another PC; this one is disconnected (§3.3 single active login).</summary>
    Task SignedOutElsewhere(string machineName);

    /// <summary>The official verdict of a submission (§13.1 step 7).</summary>
    Task VerdictReady(VerdictReport report);

    /// <summary>§13.8: the teacher returned reviewed work (My Work, FR-S-18).</summary>
    Task WorkReturned(WorkReturnedNotice notice);

    /// <summary>FR-T-35: the teacher answered a clarification request about this submission.</summary>
    Task ClarificationAnswered(long submissionId);

    /// <summary>§18.3: the teacher pushed an update to the lab; install it from the Hub's feed (never during a session).</summary>
    Task UpdateAvailable(UpdateNotice notice);
}

public enum BroadcastSeverity : byte { Info, Warning, Urgent }

/// <summary>Session policies the student PC enforces (§8.2, §10).</summary>
public sealed record SessionPolicies(
    bool AllowExternalPaste,
    bool AllowAutoComplete,
    ShieldTrigger ShieldTrigger,
    int? IdleShieldSeconds,
    bool StrictLockdown);

/// <param name="Timer">The countdown now (pauses and extensions included); null for an untimed activity.</param>
public sealed record SessionInfo(
    int LabSessionId,
    string ActivityTitle,
    string SectionCode,
    DateTimeOffset? StartedAt,
    int? DurationMinutes,
    SessionPolicies Policies,
    SessionTimer? Timer = null);

/// <summary>The session countdown (FR-S-14, FR-T-16). <see cref="RemainingSeconds"/> is null for an untimed activity.</summary>
public sealed record SessionTimer(int? RemainingSeconds, bool Paused);

/// <summary>How locked down a student PC is during a session (§9).</summary>
public enum LockdownState : byte
{
    /// <summary>Not in a session.</summary>
    Off,

    /// <summary>HASA Guard engaged: kiosk window, keyboard hook, policies and the process watchdog.</summary>
    Locked,

    /// <summary>The lab turned lockdown on but HASA Guard isn't running: kiosk window and keyboard hook only.</summary>
    KioskOnly,

    /// <summary>In a session without lockdown (HASA Guard isn't installed, or the lab turned lockdown off).</summary>
    Unprotected,

    /// <summary>Released during the session: unlock code, emergency release, or a fail-safe.</summary>
    Released,
}

/// <param name="Detail">Why, for the teacher (e.g. "Unlocked with the teacher's code").</param>
public sealed record LockdownStatus(LockdownState State, string? Detail = null);

/// <summary>FR-T-12: what the student has on screen.</summary>
public sealed record CodeUpdate(int ProblemId, LanguageId Language, string SourceCode);

/// <summary>FR-T-12: a local Run's result, mirrored to the teacher. <see cref="Output"/> is the first failing (or first) case's output, clipped.</summary>
public sealed record RunMirror(int ProblemId, LanguageId Language, string Summary, int Passed, int Total, string? Output);

/// <param name="Standings">The student's own results so far, per problem (empty on the first join).</param>
/// <param name="Lock">Set when the teacher has this student's screen locked, so a reconnecting PC stays locked.</param>
public sealed record JoinSessionResult(SessionInfo Session, IReadOnlyList<StudentProblem> Problems, IReadOnlyList<ProblemStanding>? Standings = null,
    ScreenLock? Lock = null);

public sealed record ScreenLock(string? Message);

/// <summary>A student's result on one activity problem: attempts, best score (the gradebook rule) and any submission still in the queue.</summary>
public sealed record ProblemStanding(int ProblemId, int Attempts, decimal BestScore, bool Solved, long? PendingSubmissionId);

/// <summary>Submit (§15.1).</summary>
/// <param name="SourceCode">The student's program. For a fill-in-the-blank problem, the filled-in program (informational only).</param>
/// <param name="Blanks">
/// Fill-in-the-blank answers by blank number (§6.2). The Hub puts them into its own copy of the template, so the locked
/// code around the blanks can't be changed by sending a different program.
/// </param>
public sealed record SubmitRequest(int ProblemId, LanguageId Language, string SourceCode, Dictionary<int, string>? Blanks = null);

/// <param name="QueuePosition">Submissions ahead of this one in the judge's queue, for "Judging… (2 ahead)".</param>
public sealed record SubmitReceipt(long SubmissionId, int QueuePosition, int ProblemId = 0);

/// <summary>
/// VerdictReady (§15.2). <see cref="Score"/> is out of <see cref="Points"/>: Σ weights of passed tests / Σ weights × points
/// (§13.1 step 5). Hidden tests carry only their verdict and time, never their input or output (FR-S-09).
/// </summary>
public sealed record VerdictReport(
    long SubmissionId,
    int ProblemId,
    LanguageId Language,
    Verdict Verdict,
    decimal Score,
    decimal Points,
    int PassedCount,
    int TotalCount,
    string? CompileOutput,
    long MaxRuntimeMs,
    DateTimeOffset SubmittedAt,
    IReadOnlyList<TestVerdict> Tests);

/// <param name="Number">1-based position among the problem's tests.</param>
/// <param name="Input">Sample tests only; null for hidden tests.</param>
public sealed record TestVerdict(
    int Number,
    bool IsSample,
    Verdict Verdict,
    long RuntimeMs,
    string? Input,
    string? ExpectedOutput,
    string? ActualOutput,
    string? ErrorOutput);

public static class SubmissionLimits
{
    /// <summary>Largest accepted source, in characters (lab problems are far smaller).</summary>
    public const int MaxSourceChars = 64 * 1024;

    /// <summary>How long after time runs out (or the session ends) <see cref="ILabHubServer.SubmitFinal"/> is still accepted.</summary>
    public static readonly TimeSpan FinalSubmitGrace = TimeSpan.FromMinutes(2);

    /// <summary>Largest mirrored Run output, in characters.</summary>
    public const int MaxMirroredOutput = 4000;
}

/// <summary>
/// A problem as sent to student PCs (§15.2): statement, samples, starter code and harness. Hidden tests and the
/// reference solution are never part of this type, so they can't be sent by mistake.
/// </summary>
public sealed record StudentProblem(
    int ProblemId,
    string Title,
    string StatementMarkdown,
    string TopicCode,
    string TopicTitle,
    DifficultyLevel Difficulty,
    ProblemType Type,
    int TimeLimitMs,
    int MemoryLimitMb,
    decimal Points,
    int SortOrder,
    IReadOnlyList<StudentSample> Samples,
    IReadOnlyList<StudentProblemLanguage> Languages,
    string? DifficultyName = null,
    string? DifficultyColor = null);

public sealed record StudentSample(string Input, string? ExpectedOutput, CompareMode CompareMode);

/// <param name="Template">Fill-in-the-blank template with <c>{{blank:n}}</c> markers; null for other problem types.</param>
/// <param name="Blanks">Hints for the template's blanks. The answer rules stay on the Hub.</param>
public sealed record StudentProblemLanguage(LanguageId Language, string? StarterCode, string? Template, string? Harness,
    IReadOnlyList<BlankHint>? Blanks = null);

/// <summary>A hint the teacher wrote for one blank of a fill-in template.</summary>
public sealed record BlankHint(int No, string Hint);
