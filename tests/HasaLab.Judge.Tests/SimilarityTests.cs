using HasaLab.Core.Analysis;
using HasaLab.Core.Enums;

namespace HasaLab.Judge.Tests;

/// <summary>FR-T-22: copies are found through renaming, re-commenting and reformatting; different solutions aren't.</summary>
public class SimilarityTests
{
    private const string Original = """
        import java.util.Scanner;

        public class Main {
            public static void main(String[] args) {
                Scanner sc = new Scanner(System.in);
                int n = sc.nextInt();
                long total = 0;
                for (int i = 1; i <= n; i++) {
                    if (i % 2 == 0) {
                        total += i * i;   // squares of even numbers
                    }
                }
                System.out.println("Total: " + total);
            }
        }
        """;

    // The same program with every name changed, other comments, other strings and other layout.
    private const string Disguised = """
        import java.util.Scanner;
        /* my own solution */
        public class Main
        {
            public static void main(String[] a)
            {
                Scanner input = new Scanner(System.in);
                int count = input.nextInt();
                long sum = 0;
                for (int k = 1; k <= count; k++)
                {
                    if (k % 2 == 0) { sum += k * k; }
                }
                System.out.println("Sum = " + sum);
            }
        }
        """;

    // A different way to the same answer.
    private const string Different = """
        import java.util.Scanner;

        public class Main {
            static long square(long x) { return x * x; }

            public static void main(String[] args) {
                Scanner sc = new Scanner(System.in);
                int n = sc.nextInt();
                long total = 0;
                int even = 2;
                while (even <= n) {
                    total = total + square(even);
                    even = even + 2;
                }
                System.out.printf("Total: %d%n", total);
            }
        }
        """;

    private static double Score(string a, string b, LanguageId language = LanguageId.Java, string? starter = null) =>
        CodeSimilarity.Compare(CodeSimilarity.Fingerprints(a, language), CodeSimilarity.Fingerprints(b, language),
            starter is null ? null : CodeSimilarity.Fingerprints(starter, language)) ?? -1;

    [Fact]
    public void Names_comments_strings_and_layout_are_ignored() =>
        Assert.Equal(1.0, Score(Original, Disguised), 3);

    [Fact]
    public void A_different_solution_is_not_flagged() =>
        Assert.InRange(Score(Original, Different), 0, 0.6);

    [Fact]
    public void Tokens_keep_keywords_and_operators_and_drop_names_and_literals()
    {
        Assert.Equal(["for", "(", "int", "ID", "=", "NUM", ";", "ID", "<=", "ID", ";", "ID", "++", ")"],
            CodeSimilarity.Tokenize("for (int idx = 10; idx <= limit; idx++) // loop", LanguageId.Java));
        Assert.Equal(["def", "ID", "(", "ID", ")", ":", "return", "STR"],
            CodeSimilarity.Tokenize("def greet(name):  # hi\n    return f\"Hello, {name}\"\n", LanguageId.Python));
        Assert.Empty(CodeSimilarity.Tokenize("#include <stdio.h>\n", LanguageId.C));
        Assert.Equal(["ID", "=", "STR", ";"], CodeSimilarity.Tokenize("$x = 'a\\'b';", LanguageId.Php));
        Assert.Equal(["ID", "(", "STR", ")", ";"], CodeSimilarity.Tokenize("Write($@\"Total: {t}\");", LanguageId.CSharp));
        Assert.Equal(["ID", "=", "ID", "(", "STR", ")"], CodeSimilarity.Tokenize("elf = buf(rb'x')", LanguageId.Python));
    }

    [Fact]
    public void Short_programs_are_not_compared() =>
        Assert.Null(CodeSimilarity.Compare(CodeSimilarity.Fingerprints("print(input())", LanguageId.Python),
            CodeSimilarity.Fingerprints("print(input())", LanguageId.Python)));

    [Fact]
    public void Starter_code_everyone_was_given_does_not_count()
    {
        // Two students keep the long given skeleton and write a few different lines each: alike only because of the starter.
        const string starter = """
            import java.util.Scanner;
            public class Main {
                public static void main(String[] args) {
                    Scanner sc = new Scanner(System.in);
                    int rows = sc.nextInt();
                    int cols = sc.nextInt();
                    int[][] grid = new int[rows][cols];
                    for (int r = 0; r < rows; r++)
                        for (int c = 0; c < cols; c++)
                            grid[r][c] = sc.nextInt();
                    // your code here
                }
            }
            """;
        var a = starter.Replace("// your code here", "int best = grid[0][0]; for (int[] row : grid) for (int v : row) if (v > best) best = v; System.out.println(best);");
        var b = starter.Replace("// your code here", "long total = 0; int r = 0; while (r < rows) { total += grid[r][r % cols]; r++; } System.out.printf(\"%d%n\", total);");
        Assert.True(Score(a, b) > 0.6, "without the starter they look alike");
        var withoutStarter = Score(a, b, starter: starter);
        Assert.True(withoutStarter < 0.5 || withoutStarter == -1, $"with the starter removed they shouldn't: {withoutStarter}");
    }
}
