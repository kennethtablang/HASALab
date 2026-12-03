using HasaLab.Core.Enums;
using HasaLab.Core.Models;
using static HasaLab.Judge.Tests.JudgeFixture;

namespace HasaLab.Judge.Tests;

/// <summary>Sandbox limits (§13.5) and scoring (§13.1 step 5), exercised through Python for speed.</summary>
public class SandboxAndScoringTests
{
    [Fact]
    public async Task Runaway_printing_is_output_limit_exceeded()
    {
        var r = await JudgeAsync(LanguageId.Python, "while True:\n    print('x' * 1000)", "", "");
        Assert.Equal(Verdict.OutputLimitExceeded, r.Verdict);
    }

    [Fact]
    public async Task Allocating_past_the_cap_is_memory_limit_exceeded()
    {
        var r = await JudgeAsync(LanguageId.Python, "data = bytearray(512 * 1024 * 1024)\nprint(len(data))", "", "", memoryLimitMb: 64);
        Assert.Equal(Verdict.MemoryLimitExceeded, r.Verdict);
    }

    [Fact]
    public async Task Sleeping_is_caught_by_the_wall_clock_watchdog()
    {
        var r = await JudgeAsync(LanguageId.Python, "import time\ntime.sleep(30)", "", "", baseTimeLimitMs: 200);
        Assert.Equal(Verdict.TimeLimitExceeded, r.Verdict);
        Assert.True(r.Results[0].RuntimeMs < 5000, $"took {r.Results[0].RuntimeMs} ms");
    }

    [Fact]
    public async Task Student_program_cannot_start_other_processes()
    {
        const string code = """
            import subprocess
            try:
                subprocess.run([r"C:\Windows\System32\cmd.exe", "/c", "echo escaped"], check=True)
                print("spawned")
            except Exception as e:
                print("blocked")
            """;
        var r = await JudgeAsync(LanguageId.Python, code, "", "blocked");
        Assert.Equal(Verdict.Accepted, r.Verdict);
    }

    [Fact]
    public async Task Program_does_not_see_the_parent_environment()
    {
        Environment.SetEnvironmentVariable("HASA_SECRET_FOR_TEST", "leak");
        var r = await JudgeAsync(LanguageId.JavaScript, "console.log(process.env.HASA_SECRET_FOR_TEST ?? 'none')", "", "none");
        Assert.Equal(Verdict.Accepted, r.Verdict);
    }

    [Fact]
    public async Task Unicode_round_trips_through_stdin_and_stdout()
    {
        var r = await JudgeAsync(LanguageId.Python, "print(input().upper())", "señor niño\n", "SEÑOR NIÑO");
        Assert.Equal(Verdict.Accepted, r.Verdict);
    }

    [Fact]
    public async Task Score_is_weighted_by_passed_test_cases()
    {
        RequireToolchain(LanguageId.Python);
        var request = new JudgeRequest(LanguageId.Python, "n = int(input())\nprint(n * 2 if n < 100 else 0)",
        [
            new TestCaseSpec(1, "1", "2", Weight: 1),
            new TestCaseSpec(2, "5", "10", Weight: 1),
            new TestCaseSpec(3, "500", "1000", Weight: 2),   // fails
        ], Points: 20m);

        var r = await Engine.JudgeAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(Verdict.WrongAnswer, r.Verdict);
        Assert.Equal(2, r.PassedCount);
        Assert.Equal(3, r.TotalCount);
        Assert.Equal(10m, r.Score);   // 2 of 4 weight × 20 points
        Assert.Equal([Verdict.Accepted, Verdict.Accepted, Verdict.WrongAnswer], r.Results.Select(x => x.Verdict));
    }

    [Fact]
    public async Task Run_only_custom_input_is_not_scored()
    {
        RequireToolchain(LanguageId.Python);
        var request = new JudgeRequest(LanguageId.Python, "print(int(input()) + 1)",
        [
            new TestCaseSpec(1, "1", "2", IsSample: true),
            new TestCaseSpec(-1, "41", ExpectedOutput: null),
        ]);

        var r = await Engine.JudgeAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(Verdict.Accepted, r.Verdict);
        Assert.Equal(1, r.TotalCount);
        Assert.Equal("42", r.Results[1].ActualOutput.Trim());
    }

    [Fact]
    public async Task Missing_toolchain_is_a_system_error_not_a_student_verdict()
    {
        var empty = new Toolchains.ToolchainLocator(Path.GetTempPath(), new Dictionary<string, Toolchains.ToolchainEntry>());
        var engine = new JudgeEngine(new RunnerFactory(empty, Options), Options);

        var r = await engine.JudgeAsync(new JudgeRequest(LanguageId.Java, "class Main {}", [new TestCaseSpec(1, "", "")]),
            TestContext.Current.CancellationToken);

        Assert.Equal(Verdict.SystemError, r.Verdict);
    }

    [Fact]
    public async Task Judge_service_processes_jobs_in_parallel()
    {
        RequireToolchain(LanguageId.Python);
        var service = new JudgeService(Engine, Options);
        await service.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var jobs = Enumerable.Range(1, 6).Select(i => service.EnqueueAsync(new SubmissionJob(Guid.NewGuid(),
                new JudgeRequest(LanguageId.Python, "print(int(input()) ** 2)", [new TestCaseSpec(1, $"{i}", $"{i * i}")]))));

            var results = await Task.WhenAll(jobs);

            Assert.All(results, r => Assert.Equal(Verdict.Accepted, r.Verdict));
        }
        finally
        {
            await service.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void Toolchain_hashes_match_the_manifest()
    {
        Assert.SkipWhen(JudgeFixture.Runners.AvailableLanguages.Count() == 0, "No toolchains installed.");
        Assert.Empty(JudgeFixture.Toolchains.VerifyIntegrity());
    }
}
