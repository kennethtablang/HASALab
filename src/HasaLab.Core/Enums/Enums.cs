namespace HasaLab.Core.Enums;

/// <summary>Language row ids (§14.2 Language table). Values are persisted; never renumber.</summary>
public enum LanguageId : byte
{
    C = 1,
    Cpp = 2,
    CSharp = 3,
    Java = 4,
    Python = 5,
    Php = 6,
    JavaScript = 7,
}

/// <summary>Judge verdicts (§13.2). Accepted must stay 0: the SQL views test <c>Verdict = 0</c>.</summary>
public enum Verdict : byte
{
    Accepted = 0,
    WrongAnswer = 1,
    CompileError = 2,
    RuntimeError = 3,
    TimeLimitExceeded = 4,
    MemoryLimitExceeded = 5,
    OutputLimitExceeded = 6,
    BlankRuleFailed = 7,
    /// <summary>The judge itself failed (e.g., toolchain missing). Not the student's fault; never scored.</summary>
    SystemError = 8,
    /// <summary>Submitted and waiting in the official judge's queue (§13.6). Re-queued if the Hub restarts.</summary>
    Pending = 9,
}

/// <summary>Output comparison modes per test case (§13.3).</summary>
public enum CompareMode : byte
{
    Exact = 0,
    IgnoreTrailingWhitespace = 1,
    IgnoreAllWhitespace = 2,
    CaseInsensitive = 3,
    FloatTolerance = 4,
}

/// <summary>The eight difficulty levels (§6.5). Mirrors the Difficulty lookup table.</summary>
public enum DifficultyLevel : byte
{
    SuperEasy = 1,
    Easy = 2,
    Mild = 3,
    Average = 4,
    MidAverage = 5,
    Hard = 6,
    ExtraHard = 7,
    SuperHard = 8,
}

/// <summary>Problem types (§6). FixBug and PredictOutput are v2.</summary>
public enum ProblemType : byte
{
    WriteProgram = 1,
    FillBlanks = 2,
    FixBug = 3,
    PredictOutput = 4,
}

/// <summary>Accepted-answer rule for a fill-in blank (§14.2 Blank.MatchMode).</summary>
public enum BlankMatchMode : byte
{
    None = 0,
    Exact = 1,
    CaseInsensitive = 2,
    Regex = 3,
}
