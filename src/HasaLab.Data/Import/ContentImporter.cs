using HasaLab.Core.Content;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Data.Import;

public sealed record ImportReport(int TopicsAdded, int TopicsUpdated, int ProblemsAdded, int ProblemsUpdated, IReadOnlyList<string> Warnings)
{
    public override string ToString() =>
        $"Topics: {TopicsAdded} added, {TopicsUpdated} updated · Problems: {ProblemsAdded} added, {ProblemsUpdated} updated"
        + (Warnings.Count > 0 ? $" · {Warnings.Count} warning(s)" : "");
}

/// <summary>
/// Loads the bundled curriculum and problem bank (<c>content/</c>, §5–6) into HasaLabDb. Safe to run again after
/// the content changes: topics are matched by code and problems by folder name (<see cref="Problem.ExternalKey"/>),
/// so they are updated in place. Imported problems are published (the bank is validated by <c>hasa-judge validate</c>).
/// Problems that teachers created in HASA Console are never touched.
/// </summary>
public static class ContentImporter
{
    public static async Task<ImportReport> ImportAsync(HasaLabDbContext db, ProblemBank bank, CancellationToken ct = default)
    {
        var warnings = new List<string>();
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // ── Topics ──────────────────────────────────────────────────────────────────
        var topics = await db.Topics.ToDictionaryAsync(t => t.Code, StringComparer.OrdinalIgnoreCase, ct);
        int topicsAdded = 0, topicsUpdated = 0;
        foreach (var (source, order) in bank.Curriculum.Topics.Select((t, i) => (t, i + 1)))
        {
            if (!topics.TryGetValue(source.Code, out var topic))
            {
                topic = new Topic { Code = source.Code };
                db.Topics.Add(topic);
                topics[source.Code] = topic;
                topicsAdded++;
            }
            else
            {
                topicsUpdated++;
            }
            topic.Module = source.Module;
            topic.Title = source.Title;
            topic.Description = source.Description;
            topic.LanguageId = source.Language?.Id;
            topic.SortOrder = order;
        }
        await db.SaveChangesAsync(ct);

        // ── Problems ────────────────────────────────────────────────────────────────
        var existing = await db.Problems
            .Where(p => p.ExternalKey != null)
            .Include(p => p.Languages).ThenInclude(l => l.Blanks)
            .Include(p => p.TestCases)
            .ToDictionaryAsync(p => p.ExternalKey!, StringComparer.OrdinalIgnoreCase, ct);
        int problemsAdded = 0, problemsUpdated = 0;

        foreach (var package in bank.Problems)
        {
            var key = Path.GetFileName(package.Directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (!topics.TryGetValue(package.TopicCode, out var topic))
            {
                warnings.Add($"{key}: unknown topic {package.TopicCode}; skipped.");
                continue;
            }

            if (!existing.TryGetValue(key, out var problem))
            {
                problem = new Problem { ExternalKey = key, CreatedAt = now };
                db.Problems.Add(problem);
                problemsAdded++;
            }
            else
            {
                problemsUpdated++;
            }

            problem.Topic = topic;
            problem.Title = package.Title;
            problem.StatementMarkdown = package.StatementMarkdown;
            problem.ProblemType = package.Type;
            problem.DifficultyId = package.Difficulty;
            problem.BloomLevel = package.BloomLevel;
            problem.TimeLimitMs = package.TimeLimitMs;
            problem.MemoryLimitMb = package.MemoryLimitMb;
            problem.IsPublished = true;
            problem.UpdatedAt = now;

            SyncLanguages(problem, package);
            SyncTests(problem, package);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new ImportReport(topicsAdded, topicsUpdated, problemsAdded, problemsUpdated, warnings);
    }

    private static void SyncLanguages(Problem problem, ProblemPackage package)
    {
        problem.Languages.RemoveAll(l => !package.Languages.ContainsKey(l.LanguageId));
        foreach (var (id, content) in package.Languages)
        {
            var language = problem.Languages.FirstOrDefault(l => l.LanguageId == id);
            if (language is null)
            {
                language = new ProblemLanguage { LanguageId = id };
                problem.Languages.Add(language);
            }
            language.StarterCode = content.Starter;
            language.HarnessCode = content.Harness;
            language.ReferenceSolution = content.Solution;
            language.Template = content.Template;
            SyncBlanks(language, content.Blanks);
        }
    }

    /// <summary>Replaces a language's blank rules (nothing references blank rows, so they can simply be recreated).</summary>
    public static void SyncBlanks(ProblemLanguage language, IReadOnlyList<BlankSpec>? blanks)
    {
        language.Blanks.Clear();
        foreach (var b in blanks ?? [])
            language.Blanks.Add(new Blank
            {
                BlankNo = b.No, MatchMode = b.Match,
                AcceptedPattern = string.IsNullOrWhiteSpace(b.Pattern) ? null : b.Pattern,
                Hint = string.IsNullOrWhiteSpace(b.Hint) ? null : b.Hint.Trim(),
            });
    }

    /// <summary>
    /// Updates tests position by position, so a test that submissions already reference keeps its id. Extra old tests
    /// are removed; if one is referenced by a submission, SQL Server refuses (Restrict) and the import rolls back.
    /// </summary>
    private static void SyncTests(Problem problem, ProblemPackage package)
    {
        var tests = problem.TestCases.OrderBy(t => t.SortOrder).ToList();
        for (var i = 0; i < package.Tests.Count; i++)
        {
            var source = package.Tests[i];
            var test = i < tests.Count ? tests[i] : null;
            if (test is null)
            {
                test = new TestCase();
                problem.TestCases.Add(test);
            }
            test.SortOrder = i + 1;
            test.Name = source.Name;
            test.Input = source.Input;
            test.ExpectedOutput = source.ExpectedOutput;
            test.IsSample = source.IsSample;
            test.Weight = source.Weight;
            test.CompareMode = package.CompareMode;
            test.FloatEpsilon = package.CompareMode == CompareMode.FloatTolerance ? 1e-6 : null;
        }
        foreach (var extra in tests.Skip(package.Tests.Count)) problem.TestCases.Remove(extra);
    }
}
