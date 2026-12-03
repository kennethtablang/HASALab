using HasaLab.Core.Enums;
using static HasaLab.Judge.Tests.JudgeFixture;

namespace HasaLab.Judge.Tests;

/// <summary>
/// §12.9 step 5: Hello World, wrong answer, infinite loop (TLE), runtime error and compile error
/// for each of the seven languages.
/// </summary>
public class LanguageRunnerTests
{
    /// <summary>Per language: [sum of two integers, infinite loop, uncaught error, compile error].</summary>
    private static readonly Dictionary<LanguageId, string[]> Programs = new()
    {
        [LanguageId.C] =
        [
            "#include <stdio.h>\nint main(void){ long long a,b; scanf(\"%lld %lld\",&a,&b); printf(\"%lld\\n\",a+b); return 0; }",
            "int main(void){ volatile unsigned long long x = 0; for(;;) x++; }",
            "int main(void){ volatile int *p = 0; *p = 1; return 0; }",
            "int main(void){ return undeclared_variable; }",
        ],
        [LanguageId.Cpp] =
        [
            "#include <iostream>\nint main(){ long long a,b; std::cin >> a >> b; std::cout << a + b << '\\n'; }",
            "int main(){ volatile unsigned long long x = 0; for(;;) x++; }",
            "#include <stdexcept>\nint main(){ throw std::runtime_error(\"boom\"); }",
            "int main(){ std::string s; }",
        ],
        [LanguageId.CSharp] =
        [
            "var p = Console.ReadLine()!.Split(' ');\nConsole.WriteLine(long.Parse(p[0]) + long.Parse(p[1]));",
            "while (true) { }",
            "throw new InvalidOperationException(\"boom\");",
            "int x = \"not a number\";",
        ],
        [LanguageId.Java] =
        [
            "import java.util.Scanner;\npublic class Main { public static void main(String[] a) { Scanner s = new Scanner(System.in); System.out.println(s.nextLong() + s.nextLong()); } }",
            "public class Main { public static void main(String[] a) { while (true) { } } }",
            "public class Main { public static void main(String[] a) { throw new RuntimeException(\"boom\"); } }",
            "public class Main { public static void main(String[] a) { int x = \"no\"; } }",
        ],
        [LanguageId.Python] =
        [
            "a, b = map(int, input().split())\nprint(a + b)",
            "while True:\n    pass",
            "raise ValueError('boom')",
            "def broken(:\n    pass",
        ],
        [LanguageId.Php] =
        [
            "<?php\n[$a, $b] = array_map('intval', explode(' ', trim(fgets(STDIN))));\necho $a + $b, \"\\n\";",
            "<?php\nwhile (true) { }",
            "<?php\nthrow new Exception('boom');",
            "<?php\n$x = ;",
        ],
        [LanguageId.JavaScript] =
        [
            "const [a, b] = require('fs').readFileSync(0, 'utf8').trim().split(/\\s+/).map(Number);\nconsole.log(a + b);",
            "while (true) { }",
            "throw new Error('boom');",
            "let x = ;",
        ],
    };

    public static TheoryData<LanguageId> Languages => [.. Programs.Keys];

    [Theory, MemberData(nameof(Languages))]
    public async Task Correct_program_is_accepted(LanguageId language)
    {
        var r = await JudgeAsync(language, Programs[language][0], "20 22\n", "42");
        Assert.True(r.Verdict == Verdict.Accepted, $"{r.Verdict}: {r.CompileOutput}{r.Results.FirstOrDefault()?.Stderr}");
        Assert.Equal(100m, r.Score);
    }

    [Theory, MemberData(nameof(Languages))]
    public async Task Wrong_output_is_wrong_answer(LanguageId language)
    {
        var r = await JudgeAsync(language, Programs[language][0], "20 22\n", "43");
        Assert.Equal(Verdict.WrongAnswer, r.Verdict);
        Assert.Equal("42", r.Results[0].ActualOutput.Trim());
        Assert.Equal(0m, r.Score);
    }

    [Theory, MemberData(nameof(Languages))]
    public async Task Infinite_loop_is_time_limit_exceeded(LanguageId language)
    {
        var r = await JudgeAsync(language, Programs[language][1], "", "", baseTimeLimitMs: 400);
        Assert.Equal(Verdict.TimeLimitExceeded, r.Verdict);
    }

    [Theory, MemberData(nameof(Languages))]
    public async Task Uncaught_error_is_runtime_error(LanguageId language)
    {
        var r = await JudgeAsync(language, Programs[language][2], "", "");
        Assert.Equal(Verdict.RuntimeError, r.Verdict);
        Assert.NotEqual(0, r.Results[0].ExitCode);
    }

    [Theory, MemberData(nameof(Languages))]
    public async Task Syntax_or_type_error_is_compile_error(LanguageId language)
    {
        var r = await JudgeAsync(language, Programs[language][3], "", "");
        Assert.Equal(Verdict.CompileError, r.Verdict);
        Assert.False(string.IsNullOrWhiteSpace(r.CompileOutput));
        // The sandbox folder must not leak into messages shown to students.
        Assert.DoesNotContain(Options.SandboxRoot, r.CompileOutput, StringComparison.OrdinalIgnoreCase);
    }
}
