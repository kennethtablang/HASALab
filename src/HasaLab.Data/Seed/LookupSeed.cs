using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;

namespace HasaLab.Data.Seed;

/// <summary>
/// Fixed lookup rows seeded by migrations (<c>HasData</c>): the 7 languages (§4) and the 8 difficulty levels (§6.5).
/// Topics and problems come from the problem bank instead (<see cref="Import.ContentImporter"/>), because the
/// curriculum is content that teachers edit.
/// </summary>
public static class LookupSeed
{
    // Informational copies of the commands the built-in compiler runs (HasaLab.Judge.Runners).
    private static readonly Dictionary<LanguageId, (string? Compile, string Run, string Syntax)> Commands = new()
    {
        [LanguageId.C] = ("gcc main.c -O2 -std=c17 -static -o main.exe -lm", "main.exe", "C"),
        [LanguageId.Cpp] = ("g++ main.cpp -O2 -std=c++17 -static -o main.exe", "main.exe", "C++"),
        [LanguageId.CSharp] = ("Roslyn (in-process) main.cs → main.dll", "dotnet main.dll", "C#"),
        [LanguageId.Java] = ("javac -encoding UTF-8 Main.java", "java -Xmx256m -Xss64m -XX:+UseSerialGC -cp . Main", "Java"),
        [LanguageId.Python] = ("python -I -B -X utf8 -m py_compile main.py", "python -I -B -X utf8 main.py", "Python"),
        [LanguageId.Php] = ("php -n -l main.php", "php -n -d display_errors=stderr main.php", "PHP"),
        [LanguageId.JavaScript] = ("node --check main.js", "node main.js", "JavaScript"),
    };

    public static IReadOnlyList<Language> Languages { get; } = LanguageInfo.All
        .Select(l => new Language
        {
            LanguageId = l.Id,
            Name = l.Name,
            FileName = l.SourceFileName,
            CompileCommand = Commands[l.Id].Compile,
            RunCommand = Commands[l.Id].Run,
            TimeMultiplier = (decimal)l.TimeMultiplier,
            SyntaxDefinition = Commands[l.Id].Syntax,
        })
        .ToList();

    public static IReadOnlyList<Difficulty> Difficulties { get; } =
    [
        Level(DifficultyLevel.SuperEasy, "Super Easy", "#22C55E", 5, 1000, "One concept, almost no logic: print, read, a single formula."),
        Level(DifficultyLevel.Easy, "Easy", "#84CC16", 10, 1000, "One concept with a simple decision or loop."),
        Level(DifficultyLevel.Mild, "Mild", "#EAB308", 15, 1000, "Two concepts combined, e.g. a loop with a condition."),
        Level(DifficultyLevel.Average, "Average", "#F59E0B", 20, 1500, "Several steps; arrays/strings or a few small methods/classes."),
        Level(DifficultyLevel.MidAverage, "Mid Average", "#F97316", 25, 1500, "Multi-step logic or a small class design with edge cases."),
        Level(DifficultyLevel.Hard, "Hard", "#EF4444", 35, 2000, "Non-obvious algorithm or a multi-class design (inheritance, interfaces)."),
        Level(DifficultyLevel.ExtraHard, "Extra Hard", "#A855F7", 45, 2000, "Combines several advanced topics; careful efficiency or design needed."),
        Level(DifficultyLevel.SuperHard, "Super Hard", "#7C3AED", 60, 3000, "Contest-level: efficient algorithms and many edge cases."),
    ];

    private static Difficulty Level(DifficultyLevel id, string name, string color, decimal points, int timeLimitMs, string description) =>
        new()
        {
            DifficultyId = id,
            Name = name,
            ColorHex = color,
            DefaultPoints = points,
            DefaultTimeLimitMs = timeLimitMs,
            Description = description,
        };
}
