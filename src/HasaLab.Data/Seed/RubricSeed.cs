using HasaLab.Core.Entities;

namespace HasaLab.Data.Seed;

/// <summary>
/// The default rubrics of §13.7.1: a general one (the five common criteria, 6 points each = 30) and one per module
/// (Procedural = 1, OOP = 2, Event-driven = 3), where a module criterion replaces Documentation's weight so every
/// default rubric is still worth 30 points. Teachers copy and edit them in the Rubric Builder (FR-T-28).
/// </summary>
public static class RubricSeed
{
    public static IReadOnlyList<Rubric> Rubrics { get; } =
    [
        new() { RubricId = 1, Name = "General default", Module = null, IsDefault = true },
        new() { RubricId = 2, Name = "Procedural default", Module = 1, IsDefault = true },
        new() { RubricId = 3, Name = "OOP default", Module = 2, IsDefault = true },
        new() { RubricId = 4, Name = "Event-driven default", Module = 3, IsDefault = true },
    ];

    private static readonly (string Name, string Description)[] Common =
    [
        ("Readability and naming",
            "Meaningful identifiers; the language's naming conventions (C# .NET guidelines, Java camelCase/PascalCase, Python PEP 8, PHP PSR-12, JS camelCase with const/let); consistent indentation."),
        ("Structure and modularity",
            "Logic split into functions/methods; no copy-pasted blocks; no 'god' main."),
        ("Efficiency",
            "No unnecessary loops or recomputation; appropriate data structures; reasonable time complexity."),
        ("Robustness",
            "Handles edge cases (empty input, zero, negatives, bounds); validates input; avoids crashes."),
        ("Documentation",
            "Helpful comments where the logic isn't obvious, without over-commenting."),
    ];

    private static readonly Dictionary<int, (string Name, string Description)> ModuleCriterion = new()
    {
        [2] = ("Procedural design",
            "Correct choice of control structures (for vs while, switch vs if), proper function decomposition, no global variables."),
        [3] = ("Object-oriented design",
            "Encapsulation (private fields + accessors), inheritance vs composition chosen well, polymorphism used correctly, one responsibility per class."),
        [4] = ("Event handling",
            "Correct subscribe/unsubscribe, null-safe event invocation (?.Invoke), loose coupling between publisher and subscriber, meaningful event args."),
    };

    public static IReadOnlyList<RubricCriterion> Criteria { get; } = Build();

    private static List<RubricCriterion> Build()
    {
        var criteria = new List<RubricCriterion>();
        var id = 1;
        foreach (var rubric in Rubrics)
        {
            var hasModule = ModuleCriterion.TryGetValue(rubric.RubricId, out var extra);
            var order = 1;
            foreach (var (name, description) in Common)
            {
                // Module rubrics: Documentation drops to 3 and Efficiency to 3 to make room for the 6-point module criterion.
                var points = hasModule && name is "Documentation" or "Efficiency" ? 3 : 6;
                criteria.Add(new RubricCriterion
                {
                    CriterionId = id++, RubricId = rubric.RubricId, Name = name, Description = description,
                    MaxPoints = points, SortOrder = order++,
                });
            }
            if (hasModule)
            {
                criteria.Add(new RubricCriterion
                {
                    CriterionId = id++, RubricId = rubric.RubricId, Name = extra.Name, Description = extra.Description,
                    MaxPoints = 6, SortOrder = order,
                });
            }
        }
        return criteria;
    }
}
