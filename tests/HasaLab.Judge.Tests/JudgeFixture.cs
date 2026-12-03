using HasaLab.Core.Enums;
using HasaLab.Core.Models;
using HasaLab.Judge.Toolchains;

namespace HasaLab.Judge.Tests;

/// <summary>One engine for all tests, using the repo's <c>toolchains\</c> folder (tools/Get-Toolchains.ps1).</summary>
internal static class JudgeFixture
{
    public static readonly JudgeOptions Options = new()
    {
        SandboxRoot = Path.Combine(Path.GetTempPath(), "HasaLab", "sandbox-tests"),
        WorkerCount = 2,
    };

    public static readonly ToolchainLocator Toolchains = ToolchainLocator.Load();
    public static readonly RunnerFactory Runners = new(Toolchains, Options);
    public static readonly JudgeEngine Engine = new(Runners, Options);

    /// <summary>Skips the test when this PC has no toolchain for <paramref name="language"/>.</summary>
    public static void RequireToolchain(LanguageId language) =>
        Assert.SkipUnless(Runners.Get(language).IsAvailable,
            $"{language} toolchain not installed (run tools/Get-Toolchains.ps1).");

    public static Task<JudgeResult> JudgeAsync(
        LanguageId language, string source, string input, string? expected, int baseTimeLimitMs = 1000, int memoryLimitMb = 256)
    {
        RequireToolchain(language);
        return Engine.JudgeAsync(new JudgeRequest(
            language, source, [new TestCaseSpec(1, input, expected)], baseTimeLimitMs, memoryLimitMb),
            TestContext.Current.CancellationToken);
    }
}
