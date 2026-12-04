using HasaLab.Core.Enums;
using HasaLab.Judge.Assembly;
using HasaLab.Judge.Comparers;

namespace HasaLab.Judge.Tests;

public class ComparerTests
{
    [Theory]
    [InlineData(CompareMode.Exact, "1\n2\n", "1\r\n2\r\n", true)]
    [InlineData(CompareMode.Exact, "1\n2", "1\n2\n", false)]
    [InlineData(CompareMode.IgnoreTrailingWhitespace, "1\n2", "1   \n2\n\n\n", true)]
    [InlineData(CompareMode.IgnoreTrailingWhitespace, "1 2", "1  2", false)]
    [InlineData(CompareMode.IgnoreAllWhitespace, "1 2\n3", "1\n2    3\n", true)]
    [InlineData(CompareMode.IgnoreAllWhitespace, "12", "1 2", false)]
    [InlineData(CompareMode.CaseInsensitive, "YES\n", "yes  ", true)]
    [InlineData(CompareMode.CaseInsensitive, "YES", "no", false)]
    [InlineData(CompareMode.FloatTolerance, "3.1415926", "3.14159260001", true)]
    [InlineData(CompareMode.FloatTolerance, "area 3.14", "area 3.15", false)]
    [InlineData(CompareMode.FloatTolerance, "area 2.0", "AREA 2.0", false)]
    public void Comparison_modes(CompareMode mode, string expected, string actual, bool matches) =>
        Assert.Equal(matches, OutputComparer.For(mode).Matches(expected, actual));
}

public class SourceAssemblerTests
{
    private const string Template = """
        int max = {{blank:1}};
        for ({{blank:2}}) {
            if (nums[i] > max) { {{blank:3}} }
        }
        """;

    [Fact]
    public void Finds_blanks_in_order() =>
        Assert.Equal([1, 2, 3], SourceAssembler.FindBlanks(Template));

    [Fact]
    public void Fills_blanks_and_leaves_missing_ones_empty()
    {
        var filled = SourceAssembler.FillBlanks(Template, new Dictionary<int, string>
        {
            [1] = "nums[0]",
            [2] = "int i = 1; i < nums.length; i++",
        });

        Assert.Contains("int max = nums[0];", filled);
        Assert.Contains("for (int i = 1; i < nums.length; i++)", filled);
        Assert.DoesNotContain("{{blank", filled);
    }

    [Fact]
    public void Blank_rules_report_failing_blanks()
    {
        BlankRule[] rules =
        [
            new(1, BlankMatchMode.Exact, "nums[0]"),
            new(2, BlankMatchMode.Regex, @"int\s+i\s*=.*"),
            new(3, BlankMatchMode.CaseInsensitive, "MAX = NUMS[I];"),
        ];
        var answers = new Dictionary<int, string>
        {
            [1] = "nums[0]",
            [2] = "i = 1; i < n; i++",   // missing "int": fails the regex
            [3] = "max = nums[i];",
        };

        Assert.Equal([2], SourceAssembler.CheckBlankRules(rules, answers));
    }

    [Fact]
    public void Answers_are_read_back_from_a_filled_in_program()
    {
        var answers = new Dictionary<int, string> { [1] = "nums[0]", [2] = "int i = 1; i < n; i++", [3] = "max = nums[i];\n            count++;" };
        var filled = SourceAssembler.FillBlanks(Template, answers).Replace("\n", "\r\n");   // line endings don't matter

        var read = SourceAssembler.TryExtractAnswers(Template, filled);

        Assert.NotNull(read);
        Assert.Equal("nums[0]", read[1]);
        Assert.Equal("int i = 1; i < n; i++", read[2]);
        Assert.Equal("max = nums[i];\n            count++;", read[3]);
        Assert.Equal("", SourceAssembler.TryExtractAnswers(Template, SourceAssembler.FillBlanks(Template, new Dictionary<int, string>()))![1]);
    }

    [Fact]
    public void A_program_that_changes_the_locked_code_does_not_fit_the_template()
    {
        var changed = SourceAssembler.FillBlanks(Template, new Dictionary<int, string> { [1] = "0", [2] = ";;", [3] = "x" })
            .Replace("if (nums[i] > max)", "if (true)");
        Assert.Null(SourceAssembler.TryExtractAnswers(Template, changed));
    }

    [Theory]
    [InlineData("int x = 1;", "has no blanks")]
    [InlineData("a {{blank:1}} b {{blank:1}}", "uses {{blank:1}} twice")]
    [InlineData("a {{blank:1}}{{blank:2}} b", "touching")]
    [InlineData("a {{blank:2}} b {{blank:1}} c", null)]
    public void Templates_are_checked(string template, string? problem)
    {
        var result = SourceAssembler.CheckTemplate(template);
        if (problem is null) Assert.Null(result);
        else Assert.Contains(problem, result);
    }

    [Fact]
    public void Answers_round_trip_as_json()
    {
        var answers = new Dictionary<int, string> { [2] = "b \"quoted\"\nline", [1] = "a" };
        var json = SourceAssembler.SerializeAnswers(answers);
        Assert.Equal(answers, SourceAssembler.ParseAnswers(json));
        Assert.Null(SourceAssembler.ParseAnswers("print('hello')"));
        Assert.Null(SourceAssembler.ParseAnswers("{ \"x\": \"1\" }"));
        Assert.Null(SourceAssembler.ParseAnswers(null));
    }

    [Fact]
    public void Harness_follows_student_code_so_line_numbers_are_unchanged()
    {
        var assembled = SourceAssembler.Assemble("class Thermostat { }\n", "public static class Program { }");
        Assert.StartsWith("class Thermostat { }", assembled.Code);
        Assert.EndsWith("public static class Program { }\n", assembled.Code);
        Assert.Equal(0, assembled.StudentLineOffset);
    }
}

public class CompilerMessageParserTests
{
    [Theory]
    [InlineData("main.c:3:5: error: 'x' undeclared", 3)]
    [InlineData("Main.java:12: error: incompatible types", 12)]
    [InlineData("main.cs(7,13): error CS0029: Cannot implicitly convert type", 7)]
    [InlineData("  File \"main.py\", line 4", 4)]
    [InlineData("PHP Parse error:  syntax error, unexpected token \";\" in main.php on line 2", 2)]
    [InlineData("main.js:9", 9)]
    [InlineData("1 error", null)]
    public void Finds_the_source_line(string text, int? line) =>
        Assert.Equal(line, HasaLab.Judge.Diagnostics.CompilerMessageParser.Parse(text)[0].Line);
}
