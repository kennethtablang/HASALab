namespace HasaLab.Judge;

public sealed class JudgeOptions
{
    /// <summary>
    /// Parent folder of the per-run work folders. The teacher PC uses
    /// <c>%ProgramData%\HasaLab\sandbox</c> (§13.1); the student PC uses its temp folder.
    /// </summary>
    public string SandboxRoot { get; set; } = Path.Combine(Path.GetTempPath(), "HasaLab", "sandbox");

    /// <summary>Wall-clock limit for the compile step (§13.1 step 3).</summary>
    public int CompileTimeoutMs { get; set; } = 10_000;

    /// <summary>Captured stdout/stderr per test case before Output Limit Exceeded (§13.1 step 4).</summary>
    public int OutputLimitChars { get; set; } = 64 * 1024;

    /// <summary>Parallel judge workers: about physical cores − 1 (§13.6).</summary>
    public int WorkerCount { get; set; } = Math.Max(1, Environment.ProcessorCount / 2 - 1);

    public static JudgeOptions ForTeacherPc() => new()
    {
        SandboxRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "HasaLab", "sandbox"),
    };
}
