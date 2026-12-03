using HasaLab.Core.Enums;
using HasaLab.Core.Models;

namespace HasaLab.Core.Abstractions;

/// <summary>
/// One supported language. Compile and execute are separate so a submission is compiled once
/// and then run against every test case in the same work folder.
/// </summary>
public interface ILanguageRunner
{
    LanguageId Language { get; }

    /// <summary>True when this PC has the toolchain the runner needs.</summary>
    bool IsAvailable { get; }

    /// <summary>Writes the source into <paramref name="workDir"/> and compiles (or syntax-checks) it.</summary>
    Task<CompileResult> CompileAsync(string sourceCode, string workDir, CancellationToken ct = default);

    /// <summary>Runs the program compiled in <paramref name="workDir"/> once, in a sandbox.</summary>
    Task<ExecutionResult> ExecuteAsync(string workDir, string stdin, ExecutionLimits limits, CancellationToken ct = default);
}

/// <summary>Decides whether a program's output matches the expected output (§13.3).</summary>
public interface IOutputComparer
{
    bool Matches(string expected, string actual);
}
