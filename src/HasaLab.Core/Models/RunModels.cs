using HasaLab.Core.Enums;

namespace HasaLab.Core.Models;

/// <summary>Resource limits for one execution of a student program (§13.5).</summary>
/// <param name="TimeLimitMs">CPU time limit, already scaled by the language multiplier.</param>
/// <param name="MemoryLimitMb">Committed-memory cap for the program's Job Object.</param>
/// <param name="OutputLimitBytes">stdout/stderr cap; exceeding it is OLE (§13.1 step 4).</param>
public sealed record ExecutionLimits(int TimeLimitMs, int MemoryLimitMb = 256, int OutputLimitBytes = 64 * 1024)
{
    /// <summary>Wall-clock watchdog: 2× the CPU limit, catches sleep and blocking reads (§13.5).</summary>
    public int WallClockLimitMs => TimeLimitMs * 2;
}

/// <summary>How a single execution ended, before any output comparison.</summary>
public enum ExecutionStatus : byte
{
    Completed,
    RuntimeError,
    TimeLimitExceeded,
    MemoryLimitExceeded,
    OutputLimitExceeded,
}

public sealed record CompileResult(bool Success, string Output, long ElapsedMs)
{
    public static CompileResult NotNeeded { get; } = new(true, "", 0);
}

public sealed record ExecutionResult(
    ExecutionStatus Status,
    string Stdout,
    string Stderr,
    int ExitCode,
    long RuntimeMs,
    long CpuTimeMs,
    long PeakMemoryKb);

/// <summary>A one-off run with a single stdin, e.g. the student's Custom Input box.</summary>
/// <param name="BaseTimeLimitMs">Limit before the language multiplier is applied.</param>
public sealed record RunRequest(
    LanguageId Language,
    string SourceCode,
    string Stdin,
    int BaseTimeLimitMs = 2000,
    int MemoryLimitMb = 256);

public sealed record RunResult(
    bool Compiled,
    string CompileOutput,
    string Stdout,
    string Stderr,
    int ExitCode,
    long RuntimeMs,
    ExecutionStatus Status)
{
    public bool TimedOut => Status == ExecutionStatus.TimeLimitExceeded;
}
