using System.Collections.Concurrent;
using System.Text;
using HasaLab.Core.Content;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Judge;

/// <summary>Problem-bank tooling: generate expected outputs, validate every reference solution, write docs.</summary>
internal static class ProblemBankCommands
{
    /// <summary>Preferred language for producing expected outputs (Python first: simplest to read and audit).</summary>
    private static readonly LanguageId[] CanonicalOrder =
        [LanguageId.Python, LanguageId.Java, LanguageId.CSharp, LanguageId.Cpp, LanguageId.JavaScript, LanguageId.Php, LanguageId.C];

    public static string RequireRoot(string? root) =>
        root ?? ProblemBank.FindRoot() ?? throw new DirectoryNotFoundException("content/curriculum.json not found; pass the content folder.");

    /// <summary>Writes tests/NN.out from the canonical reference solution wherever it is missing (or all with --force).</summary>
    public static async Task<int> GenerateOutputsAsync(JudgeEngine engine, string root, string? filter, bool force)
    {
        var bank = ProblemBank.Load(root);
        var failures = 0;
        foreach (var p in Select(bank, filter))
        {
            var lang = CanonicalOrder.FirstOrDefault(l => p.Languages.TryGetValue(l, out var c) && c.Solution is not null);
            if (lang == 0) { Console.WriteLine($"  ⚠ {p.Slug}: no reference solution"); continue; }

            var todo = p.Tests.Where(t => force || t.ExpectedOutput is null).ToList();
            if (todo.Count == 0) continue;

            var request = ProblemJudging.BuildRequest(p, lang, p.Languages[lang].Solution!, samplesOnly: false);
            // Run every test input as run-only to capture outputs.
            request = request with { TestCases = todo.Select((t, i) => new HasaLab.Core.Models.TestCaseSpec(i + 1, t.Input, null)).ToList() };
            var result = await engine.JudgeAsync(request);
            if (result.Verdict != Verdict.Accepted)
            {
                failures++;
                Console.WriteLine($"  ❌ {p.Slug} ({LanguageInfo.Get(lang).Name}): {result.Verdict} {result.CompileOutput}");
                foreach (var r in result.Results.Where(r => r.Verdict != Verdict.Accepted))
                    Console.WriteLine($"     test {todo[r.TestCaseId - 1].Name}: {r.Verdict} {r.Stderr}");
                continue;
            }
            foreach (var (test, r) in todo.Zip(result.Results))
                await File.WriteAllTextAsync(Path.Combine(p.Directory, "tests", test.Name + ".out"), r.ActualOutput);
            Console.WriteLine($"  ✍ {p.Slug}: {todo.Count} outputs from {LanguageInfo.Get(lang).Name}");
        }
        return failures == 0 ? 0 : 1;
    }

    /// <summary>
    /// FR-T-06 for the whole bank: structural checks, then every reference solution in every language
    /// must be Accepted on every test, comfortably inside the time limit.
    /// </summary>
    public static async Task<int> ValidateAsync(JudgeEngine engine, string root, string? filter)
    {
        var bank = ProblemBank.Load(root);
        var problems = Select(bank, filter).ToList();
        var issues = new ConcurrentBag<string>();
        var warnings = new ConcurrentBag<string>();
        var ids = new HashSet<int>();

        foreach (var p in problems)
        {
            if (!ids.Add(p.Id)) issues.Add($"{p.Slug}: duplicate id {p.Id}");
            if (bank.Curriculum.FindTopic(p.TopicCode) is not { } topic) issues.Add($"{p.Slug}: unknown topic {p.TopicCode}");
            else if (topic.Language is { } only && p.Languages.Keys.Any(l => l != only.Id))
                issues.Add($"{p.Slug}: topic {topic.Code} is {only.Name}-only but the problem enables other languages");
            if (string.IsNullOrWhiteSpace(p.StatementMarkdown)) issues.Add($"{p.Slug}: statement.md missing");
            if (!p.Samples.Any()) issues.Add($"{p.Slug}: no sample tests");
            if (p.Tests.Count(t => !t.IsSample) < 3) issues.Add($"{p.Slug}: fewer than 3 hidden tests");
            foreach (var t in p.Tests.Where(t => t.ExpectedOutput is null)) issues.Add($"{p.Slug}: tests/{t.Name}.out missing (run gen)");
            foreach (var (lang, c) in p.Languages)
            {
                var name = LanguageInfo.Get(lang).Name;
                if (p.Type == ProblemType.FillBlanks)
                {
                    // §6.2: each language has a template, and its reference is that template filled in, passing its own blank rules.
                    if (c.Template is null) { issues.Add($"{p.Slug}: {name} template missing"); continue; }
                    if (HasaLab.Judge.Assembly.SourceAssembler.CheckTemplate(c.Template) is { } problem) issues.Add($"{p.Slug}: {name} template {problem}");
                    if (c.Solution is null) { issues.Add($"{p.Slug}: {name} reference solution missing"); continue; }
                    var answers = HasaLab.Judge.Assembly.SourceAssembler.TryExtractAnswers(c.Template, c.Solution);
                    if (answers is null) { issues.Add($"{p.Slug}: {name} reference doesn't fit the template"); continue; }
                    var rules = (c.Blanks ?? []).Select(b => new HasaLab.Judge.Assembly.BlankRule(b.No, b.Match, b.Pattern));
                    foreach (var no in HasaLab.Judge.Assembly.SourceAssembler.CheckBlankRules(rules, answers))
                        issues.Add($"{p.Slug}: {name} blank {no}'s rule rejects the reference answer");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(c.Starter)) issues.Add($"{p.Slug}: {name} starter missing");
                // Class-based problems have a harness per language, so each language needs its own reference.
                // Full programs share language-independent tests: one reference is enough (two is better).
                if (p.UsesHarness && c.Solution is null) issues.Add($"{p.Slug}: {name} reference solution missing");
                if (p.UsesHarness && c.Harness is null) issues.Add($"{p.Slug}: {name} harness missing");
            }
            if (p.Languages.Values.All(c => c.Solution is null)) issues.Add($"{p.Slug}: no reference solution");
        }

        var passed = 0;
        var runs = problems.SelectMany(p => p.Languages.Values.Where(c => c.Solution is not null).Select(c => (p, c.Language))).ToList();
        var starterRuns = problems.Where(p => p.Type != ProblemType.FillBlanks).SelectMany(p => p.Languages.Values.Where(c => !string.IsNullOrWhiteSpace(c.Starter)).Select(c => (p, c.Language))).ToList();

        // Starters: students begin here, so each must compile (and must not already pass).
        await Parallel.ForEachAsync(starterRuns, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) },
            async (run, ct) =>
            {
                var (p, lang) = run;
                if (!engine.Runners.Get(lang).IsAvailable || p.Tests.Any(t => t.ExpectedOutput is null)) return;
                var r = await engine.JudgeAsync(ProblemJudging.BuildRequest(p, lang, p.Languages[lang].Starter, samplesOnly: true), ct);
                var name = LanguageInfo.Get(lang).Name;
                if (r.Verdict is Verdict.CompileError or Verdict.SystemError)
                    issues.Add($"{p.Slug}: {name} starter → {r.Verdict}. {r.CompileOutput.Split('\n').FirstOrDefault()}");
                else if (r.Verdict == Verdict.Accepted)
                    issues.Add($"{p.Slug}: {name} starter already passes the samples");
            });
        await Parallel.ForEachAsync(runs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) },
            async (run, ct) =>
            {
                var (p, lang) = run;
                var info = LanguageInfo.Get(lang);
                if (!engine.Runners.Get(lang).IsAvailable) { warnings.Add($"{p.Slug}: {info.Name} toolchain not installed, skipped"); return; }
                if (p.Tests.Any(t => t.ExpectedOutput is null)) return;

                var r = await ProblemJudging.ValidateAsync(engine, p, lang, ct);
                if (r.Verdict != Verdict.Accepted)
                {
                    var first = r.Results.Select((x, i) => (x, i)).FirstOrDefault(x => x.x.Verdict != Verdict.Accepted);
                    var detail = r.Verdict == Verdict.CompileError ? r.CompileOutput.Split('\n').FirstOrDefault()
                        : first.x is null ? "" : $"test {p.Tests[first.i].Name}: got «{Clip(first.x.ActualOutput)}» {Clip(first.x.Stderr)}";
                    issues.Add($"{p.Slug}: {info.Name} reference → {r.Verdict}. {detail}");
                    return;
                }
                Interlocked.Increment(ref passed);
                var limit = info.ScaleTimeLimit(p.TimeLimitMs);
                if (r.MaxRuntimeMs > limit * 3 / 4)
                    warnings.Add($"{p.Slug}: {info.Name} reference took {r.MaxRuntimeMs} ms (wall clock) of a {limit} ms limit");
            });

        Console.WriteLine($"Problems: {problems.Count} · reference runs accepted: {passed}/{runs.Count} · starters checked: {starterRuns.Count}");
        foreach (var w in warnings.Order()) Console.WriteLine($"  ⚠ {w}");
        foreach (var i in issues.Order()) Console.WriteLine($"  ❌ {i}");
        Console.WriteLine(issues.IsEmpty ? "✅ Problem bank is valid." : $"❌ {issues.Count} issue(s).");
        return issues.IsEmpty ? 0 : 1;
    }

    /// <summary>Writes docs/Curriculum.md: every module and topic, and which problems cover them.</summary>
    public static int WriteDocs(string root, string output)
    {
        var bank = ProblemBank.Load(root);
        var sb = new StringBuilder();
        sb.AppendLine("# HASA Lab Curriculum and Problem Bank");
        sb.AppendLine();
        sb.AppendLine("> Generated from `content/curriculum.json` and `content/problems/` by `hasa-judge docs`. Do not edit by hand.");
        sb.AppendLine();
        sb.AppendLine($"**{bank.Curriculum.Topics.Count} topics · {bank.Problems.Count} problems.** Difficulty levels follow §6.5 of the specification.");
        sb.AppendLine();

        sb.AppendLine("## Problems by difficulty");
        sb.AppendLine();
        sb.AppendLine("| Level | Problems |");
        sb.AppendLine("|---|:---:|");
        foreach (var d in Enum.GetValues<DifficultyLevel>())
            sb.AppendLine($"| {(int)d}. {DifficultyName(d)} | {bank.Problems.Count(p => p.Difficulty == d)} |");
        sb.AppendLine();

        foreach (var module in bank.Curriculum.Modules)
        {
            var topics = bank.Curriculum.Topics.Where(t => t.Module == module.Id).ToList();
            if (topics.Count == 0) continue;
            sb.AppendLine($"## {module.Name}");
            sb.AppendLine();
            sb.AppendLine(module.Description);
            sb.AppendLine();
            sb.AppendLine("| Code | Topic | What students learn | Problems |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var t in topics)
            {
                var problems = bank.Problems.Where(p => string.Equals(p.TopicCode, t.Code, StringComparison.OrdinalIgnoreCase))
                    .Select(p => $"#{p.Id} {p.Title} ({DifficultyName(p.Difficulty)})");
                sb.AppendLine($"| {t.Code} | {t.Title} | {t.Description} | {string.Join("<br>", problems)} |");
            }
            sb.AppendLine();
        }

        sb.AppendLine("## All problems");
        sb.AppendLine();
        sb.AppendLine("| # | Problem | Topic | Difficulty | Kind | Languages | Tests (sample / hidden) |");
        sb.AppendLine("|---:|---|---|---|---|---|---|");
        foreach (var p in bank.Problems)
        {
            var langs = string.Join(", ", p.Languages.Keys.Select(l => LanguageInfo.Get(l).Name));
            sb.AppendLine($"| {p.Id} | {p.Title} | {p.TopicCode} | {DifficultyName(p.Difficulty)} | {(p.UsesHarness ? "Classes + harness" : "Full program")} | {langs} | {p.Samples.Count()} / {p.Tests.Count(t => !t.IsSample)} |");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output, sb.ToString());
        Console.WriteLine($"Wrote {output}");
        return 0;
    }

    private static IEnumerable<ProblemPackage> Select(ProblemBank bank, string? filter) =>
        filter is null ? bank.Problems
            : bank.Problems.Where(p => p.Slug.Contains(filter, StringComparison.OrdinalIgnoreCase) || p.Id.ToString() == filter);

    private static string Clip(string s) => s.Length <= 120 ? s.Replace("\n", "⏎") : s[..120].Replace("\n", "⏎") + "…";

    public static string DifficultyName(DifficultyLevel d) => d switch
    {
        DifficultyLevel.SuperEasy => "Super Easy",
        DifficultyLevel.MidAverage => "Mid Average",
        DifficultyLevel.ExtraHard => "Extra Hard",
        DifficultyLevel.SuperHard => "Super Hard",
        _ => d.ToString(),
    };
}
