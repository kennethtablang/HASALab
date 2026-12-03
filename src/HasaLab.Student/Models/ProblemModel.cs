using HasaLab.Core.Enums;
using HasaLab.Core.Models;

namespace HasaLab.Student.Models;

public sealed record SampleCase(string Input, string ExpectedOutput, string? Explanation = null);

/// <summary>
/// What HASA Student knows about a problem: statement, samples and starter code. Never hidden tests,
/// harness or reference solution (§15.2 ActivityLoaded).
/// </summary>
public sealed record ProblemModel(
    int Id,
    string Code,
    string Title,
    string Statement,
    string TopicCode,
    string TopicTitle,
    DifficultyLevel Difficulty,
    IReadOnlyList<string> Constraints,
    IReadOnlyList<SampleCase> Samples,
    IReadOnlyDictionary<LanguageId, string> StarterCode,
    int BaseTimeLimitMs = 1000,
    int MemoryLimitMb = 256)
{
    public IReadOnlyList<TestCaseSpec> SampleTests =>
        Samples.Select((s, i) => new TestCaseSpec(i + 1, s.Input, s.ExpectedOutput, IsSample: true)).ToList();
}

/// <summary>Display settings for the eight difficulty levels (§6.5 defaults).</summary>
public static class Difficulties
{
    public static string Name(DifficultyLevel d) => d switch
    {
        DifficultyLevel.SuperEasy => "Super Easy",
        DifficultyLevel.MidAverage => "Mid Average",
        DifficultyLevel.ExtraHard => "Extra Hard",
        DifficultyLevel.SuperHard => "Super Hard",
        _ => d.ToString(),
    };

    public static string ColorHex(DifficultyLevel d) => d switch
    {
        DifficultyLevel.SuperEasy => "#22C55E",
        DifficultyLevel.Easy => "#84CC16",
        DifficultyLevel.Mild => "#EAB308",
        DifficultyLevel.Average => "#F59E0B",
        DifficultyLevel.MidAverage => "#F97316",
        DifficultyLevel.Hard => "#EF4444",
        DifficultyLevel.ExtraHard => "#A855F7",
        _ => "#7C3AED",
    };
}

/// <summary>Built-in practice problem until problems arrive from HASA Hub (Phase 4).</summary>
public static class DemoProblems
{
    public static ProblemModel SumOfEvenNumbers { get; } = new(
        Id: 3,
        Code: "P3",
        Title: "Sum of Even Numbers",
        Statement: "Read an integer N, then N integers on the next line. Print the sum of the even ones.",
        TopicCode: "P6",
        TopicTitle: "Loops",
        Difficulty: DifficultyLevel.Mild,
        Constraints: ["1 ≤ N ≤ 1000", "−10⁶ ≤ each integer ≤ 10⁶"],
        Samples:
        [
            new("5\n1 2 3 4 6\n", "12", "2 + 4 + 6 = 12"),
            new("3\n1 3 5\n", "0", "There are no even numbers."),
            new("4\n-2 -4 7 10\n", "4", "−2 + (−4) + 10 = 4"),
        ],
        StarterCode: new Dictionary<LanguageId, string>
        {
            [LanguageId.C] = """
                #include <stdio.h>

                int main(void) {
                    int n;
                    scanf("%d", &n);
                    // TODO: read n integers and print the sum of the even ones

                    return 0;
                }
                """,
            [LanguageId.Cpp] = """
                #include <iostream>
                using namespace std;

                int main() {
                    int n;
                    cin >> n;
                    // TODO: read n integers and print the sum of the even ones

                    return 0;
                }
                """,
            [LanguageId.CSharp] = """
                int n = int.Parse(Console.ReadLine()!);
                int[] numbers = Console.ReadLine()!
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(int.Parse)
                    .ToArray();

                // TODO: print the sum of the even numbers

                """,
            [LanguageId.Java] = """
                import java.util.Scanner;

                public class Main {
                    public static void main(String[] args) {
                        Scanner sc = new Scanner(System.in);
                        int n = sc.nextInt();
                        // TODO: read n integers and print the sum of the even ones

                    }
                }
                """,
            [LanguageId.Python] = """
                n = int(input())
                numbers = list(map(int, input().split()))

                # TODO: print the sum of the even numbers

                """,
            [LanguageId.Php] = """
                <?php
                $n = (int) trim(fgets(STDIN));
                $numbers = array_map('intval', preg_split('/\s+/', trim(fgets(STDIN))));

                // TODO: print the sum of the even numbers

                """,
            [LanguageId.JavaScript] = """
                const lines = require('fs').readFileSync(0, 'utf8').trim().split('\n');
                const n = Number(lines[0]);
                const numbers = lines[1].trim().split(/\s+/).map(Number);

                // TODO: print the sum of the even numbers

                """,
        });
}
