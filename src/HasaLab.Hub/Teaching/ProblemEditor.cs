using HasaLab.Core.Content;
using HasaLab.Core.Entities;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using HasaLab.Data;
using HasaLab.Data.Import;
using HasaLab.Hub.Accounts;
using HasaLab.Protocol;
using Microsoft.EntityFrameworkCore;

namespace HasaLab.Hub.Teaching;

public sealed record TopicOption(int TopicId, string Code, string Title, byte Module, LanguageId? Language);

public sealed record DifficultyOption(DifficultyLevel Level, string Name, string ColorHex, decimal DefaultPoints, int DefaultTimeLimitMs);

/// <summary>One language of a problem as edited (FR-T-04). Null harness = whole-program problem.</summary>
/// <param name="Template">Fill-in-the-blank problems: the template with <c>{{blank:n}}</c> markers; <paramref name="Solution"/> is it filled in.</param>
/// <param name="Blanks">Fill-in-the-blank problems: optional answer rules and hints, by blank number.</param>
public sealed record LanguageDraft(LanguageId Language, string Starter, string? Harness, string? Solution,
    string? Template = null, IReadOnlyList<BlankSpec>? Blanks = null);

/// <summary>A test case as edited (FR-T-05). Null expected output = run-only test (e.g. a harness that prints its own checks).</summary>
public sealed record TestDraft(string Input, string? ExpectedOutput, bool IsSample, int Weight);

/// <summary>Who may change a problem.</summary>
public enum ProblemAccess
{
    /// <summary>The teacher's own problem.</summary>
    Editable,

    /// <summary>From the bundled problem bank: re-importing <c>content/</c> would overwrite edits, so duplicate it instead.</summary>
    Bundled,

    /// <summary>Another teacher's problem.</summary>
    NotYours,
}

/// <summary>A problem as edited in HASA Console (FR-T-03..05). <see cref="ProblemId"/> null = new.</summary>
public sealed record ProblemDraft(
    int? ProblemId,
    string Title,
    int TopicId,
    DifficultyLevel Difficulty,
    byte BloomLevel,
    ProblemType Type,
    int TimeLimitMs,
    int MemoryLimitMb,
    CompareMode CompareMode,
    string StatementMarkdown,
    IReadOnlyList<LanguageDraft> Languages,
    IReadOnlyList<TestDraft> Tests)
{
    public string Code { get; init; } = "";
    public bool IsPublished { get; init; }
    public ProblemAccess Access { get; init; } = ProblemAccess.Editable;

    /// <summary>
    /// Students have submitted to this problem: its tests, comparison, limits and harnesses are fixed (their verdicts
    /// depend on them) and no language can be removed. Statement, starters and reference solutions can still change.
    /// </summary>
    public bool JudgingLocked { get; init; }
}

public sealed record PublishResult(bool Published, ProblemValidation Validation);

/// <summary>
/// Creating and editing problems in HASA Console (FR-T-03..06) and sharing them as <c>.hasa</c> packages (FR-T-08).
/// New, edited and imported problems are drafts until they're published, and publishing first validates every
/// reference solution against every test (FR-T-06). Only published problems can be put into activities.
/// </summary>
public sealed class ProblemEditor(HasaLabDbContext db, ProblemCatalog catalog, TimeProvider clock)
{
    public const int MaxTitleLength = 150;
    public const int MaxStatementLength = 50_000;
    public const int MaxCodeLength = 64 * 1024;
    public const int MaxTestTextLength = 1024 * 1024;
    public const int MaxTests = 200;
    public const int MaxWeight = 100;
    public const int MinTimeLimitMs = 100, MaxTimeLimitMs = 20_000;
    public const int MinMemoryMb = 16, MaxMemoryMb = 1024;

    public async Task<List<TopicOption>> TopicsAsync(CancellationToken ct = default) =>
        await db.Topics.AsNoTracking().OrderBy(t => t.Module).ThenBy(t => t.SortOrder)
            .Select(t => new TopicOption(t.TopicId, t.Code, t.Title, t.Module, t.LanguageId))
            .ToListAsync(ct);

    public async Task<List<DifficultyOption>> DifficultiesAsync(CancellationToken ct = default) =>
        await db.Difficulties.AsNoTracking().OrderBy(d => d.DifficultyId)
            .Select(d => new DifficultyOption(d.DifficultyId, d.Name, d.ColorHex, d.DefaultPoints, d.DefaultTimeLimitMs))
            .ToListAsync(ct);

    /// <summary>
    /// FR-T-03a: the lab's difficulty levels (name, colour, default points, default time limit). Lab-wide, like the
    /// problem bank. Defaults apply to problems created and added to activities from now on; existing problems and
    /// activities keep their own time limits and points.
    /// </summary>
    public async Task SaveDifficultiesAsync(IReadOnlyList<DifficultyOption> levels, CancellationToken ct = default)
    {
        var rows = await db.Difficulties.ToDictionaryAsync(d => d.DifficultyId, ct);
        if (levels.Count != rows.Count || levels.Select(l => l.Level).Distinct().Count() != rows.Count || levels.Any(l => !rows.ContainsKey(l.Level)))
            throw Invalid("Every difficulty level must be saved together.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var level in levels)
        {
            var name = (level.Name ?? "").Trim();
            if (name.Length is 0 or > 30) throw Invalid($"Level {(byte)level.Level} needs a name of 1 to 30 characters.");
            if (!names.Add(name)) throw Invalid($"Two levels are called \"{name}\".");
            if (!IsColor(level.ColorHex)) throw Invalid($"\"{name}\": the colour must look like #22C55E.");
            if (level.DefaultPoints is < 0 or > 999.99m) throw Invalid($"\"{name}\": default points must be 0 to 999.99.");
            if (level.DefaultTimeLimitMs is < 100 or > 20000) throw Invalid($"\"{name}\": the default time limit must be 100 to 20000 ms.");
        }
        foreach (var level in levels)
        {
            var row = rows[level.Level];
            row.Name = level.Name!.Trim();
            row.ColorHex = level.ColorHex.ToUpperInvariant();
            row.DefaultPoints = Math.Round(level.DefaultPoints, 2);
            row.DefaultTimeLimitMs = level.DefaultTimeLimitMs;
        }
        await db.SaveChangesAsync(ct);
    }

    private static bool IsColor(string? hex) => hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);

    public async Task<ProblemDraft> GetAsync(int teacherId, int problemId, CancellationToken ct = default)
    {
        var p = await db.Problems.AsNoTracking()
                    .Include(x => x.Languages).ThenInclude(l => l.Blanks)
                    .Include(x => x.TestCases)
                    .AsSplitQuery()
                    .SingleOrDefaultAsync(x => x.ProblemId == problemId, ct)
                ?? throw NotFound();
        var tests = p.TestCases.OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId).ToList();
        return new ProblemDraft(
            p.ProblemId, p.Title, p.TopicId, p.DifficultyId, p.BloomLevel, p.ProblemType, p.TimeLimitMs, p.MemoryLimitMb,
            tests.FirstOrDefault()?.CompareMode ?? CompareMode.IgnoreTrailingWhitespace,
            p.StatementMarkdown,
            [.. p.Languages.OrderBy(l => l.LanguageId).Select(l => new LanguageDraft(l.LanguageId, l.StarterCode ?? "", l.HarnessCode, l.ReferenceSolution,
                l.Template, l.Blanks.Count == 0 ? null : l.Blanks.OrderBy(b => b.BlankNo).Select(b => new BlankSpec(b.BlankNo, b.MatchMode, b.AcceptedPattern, b.Hint)).ToList()))],
            [.. tests.Select(t => new TestDraft(t.Input, t.ExpectedOutput, t.IsSample, t.Weight))])
        {
            Code = ProblemCatalog.CodeOf(p.ExternalKey, p.ProblemId),
            IsPublished = p.IsPublished,
            Access = AccessOf(p, teacherId),
            JudgingLocked = await HasSubmissionsAsync(problemId, ct),
        };
    }

    /// <summary>
    /// Creates or updates a problem and returns its id. Changing anything that affects judging (tests, comparison,
    /// limits, languages, harness or reference solutions) turns a published problem back into a draft, so it's validated
    /// again before students see it in a new activity.
    /// </summary>
    public async Task<int> SaveAsync(int teacherId, ProblemDraft draft, CancellationToken ct = default)
    {
        var title = (draft.Title ?? "").Trim();
        await CheckAsync(draft, title, ct);
        var now = clock.GetUtcNow().UtcDateTime;

        Problem problem;
        if (draft.ProblemId is { } id)
        {
            problem = await db.Problems.Include(p => p.Languages).ThenInclude(l => l.Blanks).Include(p => p.TestCases).AsSplitQuery()
                          .SingleOrDefaultAsync(p => p.ProblemId == id, ct)
                      ?? throw NotFound();
            switch (AccessOf(problem, teacherId))
            {
                case ProblemAccess.Bundled:
                    throw Invalid("Problems from the built-in problem bank can't be edited (updating HASA Lab would undo the changes). Duplicate it and edit the copy.");
                case ProblemAccess.NotYours:
                    throw Invalid("Only the teacher who wrote this problem can edit it. Duplicate it to make your own copy.");
            }

            var judgingChanged = !SameJudging(problem, draft);
            if (judgingChanged && await HasSubmissionsAsync(id, ct) && !SameLockedParts(problem, draft))
                throw Invalid("Students have already submitted to this problem, so its type, tests, comparison, limits, harness code, template and blank rules " +
                              "can't change, and no language can be removed. Duplicate it to make a changed copy.");
            if (judgingChanged) problem.IsPublished = false;
        }
        else
        {
            problem = new Problem { CreatedBy = teacherId, CreatedAt = now, IsPublished = false };
            db.Problems.Add(problem);
        }

        problem.Title = title;
        problem.TopicId = draft.TopicId;
        problem.DifficultyId = draft.Difficulty;
        problem.BloomLevel = draft.BloomLevel;
        problem.ProblemType = draft.Type;
        problem.TimeLimitMs = draft.TimeLimitMs;
        problem.MemoryLimitMb = draft.MemoryLimitMb;
        problem.StatementMarkdown = draft.StatementMarkdown.Replace("\r\n", "\n");
        problem.UpdatedAt = now;
        SyncLanguages(problem, draft);
        SyncTests(problem, draft);

        await db.SaveChangesAsync(ct);
        return problem.ProblemId;
    }

    /// <summary>An editable copy (any problem: bundled, another teacher's, or one with submissions), as a draft.</summary>
    public async Task<int> DuplicateAsync(int teacherId, int problemId, CancellationToken ct = default)
    {
        var draft = await GetAsync(teacherId, problemId, ct);
        var title = draft.Title.Length + 7 <= MaxTitleLength ? draft.Title + " (copy)" : draft.Title;
        return await SaveAsync(teacherId, draft with { ProblemId = null, Title = title }, ct);
    }

    /// <summary>Deletes the teacher's own problem if no activity uses it and nobody has submitted to it.</summary>
    public async Task DeleteAsync(int teacherId, int problemId, CancellationToken ct = default)
    {
        var problem = await db.Problems.SingleOrDefaultAsync(p => p.ProblemId == problemId, ct) ?? throw NotFound();
        if (AccessOf(problem, teacherId) != ProblemAccess.Editable) throw Invalid("You can only delete problems you wrote.");
        if (await HasSubmissionsAsync(problemId, ct) || await db.CodeSnapshots.AnyAsync(s => s.ProblemId == problemId, ct))
            throw Invalid("Students have worked on this problem, so it's kept. Unpublish it instead.");
        if (await db.ActivityProblems.AnyAsync(a => a.ProblemId == problemId, ct))
            throw Invalid("An activity uses this problem. Remove it from the activity first, or unpublish it instead.");
        db.Problems.Remove(problem);   // languages, blanks and tests go with it
        await db.SaveChangesAsync(ct);
    }

    /// <summary>FR-T-06: validates the reference solutions and publishes the problem only if they all pass.</summary>
    public async Task<PublishResult> PublishAsync(int teacherId, int problemId, CancellationToken ct = default)
    {
        var problem = await db.Problems.SingleOrDefaultAsync(p => p.ProblemId == problemId, ct) ?? throw NotFound();
        if (AccessOf(problem, teacherId) == ProblemAccess.NotYours) throw Invalid("Only the teacher who wrote this problem can publish it.");
        var validation = await catalog.ValidateAsync(problemId, ct);
        if (!validation.IsValid) return new PublishResult(false, validation);
        problem.IsPublished = true;
        problem.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return new PublishResult(true, validation);
    }

    /// <summary>Takes the problem out of the activity builder. Activities that already have it keep it.</summary>
    public async Task UnpublishAsync(int teacherId, int problemId, CancellationToken ct = default)
    {
        var problem = await db.Problems.SingleOrDefaultAsync(p => p.ProblemId == problemId, ct) ?? throw NotFound();
        if (AccessOf(problem, teacherId) != ProblemAccess.Editable) throw Invalid("You can only unpublish problems you wrote.");
        problem.IsPublished = false;
        problem.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
    }

    // ── .hasa packages (FR-T-08) ─────────────────────────────────────────────────────────────────

    /// <summary>The problem as a package, ready for <see cref="HasaArchive.Write"/>. Reference solutions are included.</summary>
    public async Task<ProblemPackage> ExportAsync(int teacherId, int problemId, CancellationToken ct = default)
    {
        var draft = await GetAsync(teacherId, problemId, ct);
        var topic = await db.Topics.AsNoTracking().Where(t => t.TopicId == draft.TopicId).Select(t => t.Code).SingleAsync(ct);
        var externalKey = await db.Problems.Where(p => p.ProblemId == problemId).Select(p => p.ExternalKey).SingleAsync(ct);
        var number = externalKey is not null && int.TryParse(externalKey.Split('-')[0], out var n) ? n : problemId;
        return new ProblemPackage(
            number, externalKey ?? "", draft.Title, topic, draft.Difficulty, draft.BloomLevel, draft.Type, draft.TimeLimitMs, draft.MemoryLimitMb,
            draft.CompareMode, draft.StatementMarkdown,
            [.. draft.Tests.Select((t, i) => new ProblemTest((i + 1).ToString("00"), t.Input, t.ExpectedOutput, t.IsSample, t.Weight))],
            draft.Languages.ToDictionary(l => l.Language, l => new ProblemLanguageContent(l.Language, l.Starter, l.Harness, l.Solution, l.Template, l.Blanks)),
            "");
    }

    /// <summary>Adds a package as a new draft problem owned by <paramref name="teacherId"/> and returns its id.</summary>
    public async Task<int> ImportAsync(int teacherId, ProblemPackage package, CancellationToken ct = default)
    {
        var topicId = await db.Topics.Where(t => t.Code == package.TopicCode).Select(t => (int?)t.TopicId).SingleOrDefaultAsync(ct)
                      ?? throw Invalid($"This problem belongs to topic {package.TopicCode}, which isn't in this HASA Lab's curriculum.");
        var draft = new ProblemDraft(
            null, package.Title, topicId, package.Difficulty, package.BloomLevel, package.Type, package.TimeLimitMs, package.MemoryLimitMb,
            package.CompareMode, package.StatementMarkdown,
            [.. package.Languages.Values.OrderBy(l => l.Language).Select(l => new LanguageDraft(l.Language, l.Starter, l.Harness, l.Solution, l.Template, l.Blanks))],
            [.. package.Tests.Select(t => new TestDraft(t.Input, t.ExpectedOutput, t.IsSample, t.Weight))]);
        return await SaveAsync(teacherId, draft, ct);
    }

    // ── Rules ────────────────────────────────────────────────────────────────────────────────────

    private async Task CheckAsync(ProblemDraft d, string title, CancellationToken ct)
    {
        if (title.Length == 0) throw Invalid("Give the problem a title.");
        if (title.Length > MaxTitleLength) throw Invalid($"The title can be at most {MaxTitleLength} characters.");
        if (!await db.Topics.AnyAsync(t => t.TopicId == d.TopicId, ct)) throw Invalid("Pick the topic this problem practises.");
        if (!Enum.IsDefined(d.Difficulty)) throw Invalid("Pick a difficulty level.");
        if (d.BloomLevel is < 1 or > 6) throw Invalid("Bloom's level must be from 1 (Remember) to 6 (Create).");
        if (d.Type is not (ProblemType.WriteProgram or ProblemType.FixBug or ProblemType.FillBlanks))
            throw Invalid("Predict-the-output problems can't be made in this version yet.");
        if (d.TimeLimitMs is < MinTimeLimitMs or > MaxTimeLimitMs) throw Invalid($"The time limit must be between {MinTimeLimitMs} and {MaxTimeLimitMs} ms.");
        if (d.MemoryLimitMb is < MinMemoryMb or > MaxMemoryMb) throw Invalid($"The memory limit must be between {MinMemoryMb} and {MaxMemoryMb} MB.");
        if (!Enum.IsDefined(d.CompareMode)) throw Invalid("Pick how outputs are compared.");
        if (string.IsNullOrWhiteSpace(d.StatementMarkdown)) throw Invalid("Write the problem statement: what the program reads and what it prints.");
        if (d.StatementMarkdown.Length > MaxStatementLength) throw Invalid($"The statement can be at most {MaxStatementLength:N0} characters.");

        if (d.Languages.Count == 0) throw Invalid("Offer the problem in at least one language.");
        if (d.Languages.Select(l => l.Language).Distinct().Count() != d.Languages.Count) throw Invalid("A language is in the list twice.");
        foreach (var l in d.Languages)
        {
            if (!Enum.IsDefined(l.Language)) throw Invalid("Unknown language.");
            var name = LanguageInfo.Get(l.Language).Name;
            if ((l.Starter?.Length ?? 0) > MaxCodeLength || (l.Harness?.Length ?? 0) > MaxCodeLength || (l.Solution?.Length ?? 0) > MaxCodeLength)
                throw Invalid($"The {name} code is too long (at most {MaxCodeLength / 1024} KB per file).");
        }
        if (d.Type == ProblemType.FixBug && d.Languages.Any(l => string.IsNullOrWhiteSpace(l.Starter)))
            throw Invalid("A fix-the-bug problem needs the buggy code as the starter code in every language.");
        if (d.Type == ProblemType.FillBlanks)
            foreach (var l in d.Languages) CheckFillIn(l);

        if (d.Tests.Count == 0) throw Invalid("Add at least one test case.");
        if (d.Tests.Count > MaxTests) throw Invalid($"A problem can have at most {MaxTests} test cases.");
        if (!d.Tests.Any(t => t.IsSample)) throw Invalid("Mark at least one test as a sample, so students can see an example.");
        if (!d.Tests.Any(t => t.ExpectedOutput is not null)) throw Invalid("At least one test needs an expected output, or nothing can be judged.");
        for (var i = 0; i < d.Tests.Count; i++)
        {
            var t = d.Tests[i];
            if (t.Weight is < 1 or > MaxWeight) throw Invalid($"Test {i + 1}: the weight must be from 1 to {MaxWeight}.");
            if (t.Input.Length > MaxTestTextLength || (t.ExpectedOutput?.Length ?? 0) > MaxTestTextLength)
                throw Invalid($"Test {i + 1} is too large (at most 1 MB of input and of output).");
        }
    }

    public const int MaxBlankPatternLength = 500, MaxBlankHintLength = 200;

    /// <summary>§6.2: a template with numbered blanks, sensible rules, and a reference solution that fits the template.</summary>
    private static void CheckFillIn(LanguageDraft l)
    {
        var name = LanguageInfo.Get(l.Language).Name;
        if (string.IsNullOrWhiteSpace(l.Template))
            throw Invalid($"Write the {name} fill-in template: the program with {{{{blank:1}}}}, {{{{blank:2}}}}, … where students type.");
        if (l.Template.Length > MaxCodeLength) throw Invalid($"The {name} template is too long (at most {MaxCodeLength / 1024} KB).");
        if (Judge.Assembly.SourceAssembler.CheckTemplate(l.Template) is { } problem) throw Invalid($"The {name} template {problem}.");

        var numbers = Judge.Assembly.SourceAssembler.FindBlanks(l.Template);
        var rules = l.Blanks ?? [];
        if (rules.Select(b => b.No).Distinct().Count() != rules.Count) throw Invalid($"{name}: a blank has two rules.");
        foreach (var b in rules)
        {
            var label = $"{name}, blank {b.No}";
            if (!numbers.Contains(b.No)) throw Invalid($"{label}: the template has no {{{{blank:{b.No}}}}}.");
            if (!Enum.IsDefined(b.Match)) throw Invalid($"{label}: unknown answer rule.");
            if (b.Match != BlankMatchMode.None && string.IsNullOrWhiteSpace(b.Pattern)) throw Invalid($"{label}: write the accepted answer for the rule.");
            if ((b.Pattern?.Length ?? 0) > MaxBlankPatternLength) throw Invalid($"{label}: the accepted answer can be at most {MaxBlankPatternLength} characters.");
            if ((b.Hint?.Length ?? 0) > MaxBlankHintLength) throw Invalid($"{label}: the hint can be at most {MaxBlankHintLength} characters.");
            if (b.Match == BlankMatchMode.Regex)
            {
                try { _ = new System.Text.RegularExpressions.Regex(b.Pattern!, System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(250)); }
                catch (ArgumentException e) { throw Invalid($"{label}: the pattern isn't a valid regular expression ({e.Message})."); }
            }
        }
        if (!string.IsNullOrWhiteSpace(l.Solution) && Judge.Assembly.SourceAssembler.TryExtractAnswers(l.Template, l.Solution) is null)
            throw Invalid($"The {name} reference solution must be the template with its blanks filled in; the code outside the blanks differs.");
    }

    private static bool SameJudging(Problem p, ProblemDraft d) =>
        SameLockedParts(p, d)
        && p.Languages.Count == d.Languages.Count
        && d.Languages.All(l => p.Languages.Any(x => x.LanguageId == l.Language && SameCode(x.ReferenceSolution, l.Solution)));

    /// <summary>What submissions' verdicts depend on: tests, comparison, limits, harnesses, and no language removed.</summary>
    private static bool SameLockedParts(Problem p, ProblemDraft d)
    {
        var tests = p.TestCases.OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId).ToList();
        return p.ProblemType == d.Type
               && p.TimeLimitMs == d.TimeLimitMs
               && p.MemoryLimitMb == d.MemoryLimitMb
               && tests.Count == d.Tests.Count
               && tests.Zip(d.Tests).All(x => x.First.Input == Norm(x.Second.Input) && SameText(x.First.ExpectedOutput, x.Second.ExpectedOutput)
                                              && x.First.IsSample == x.Second.IsSample && x.First.Weight == x.Second.Weight
                                              && x.First.CompareMode == d.CompareMode)
               && p.Languages.All(x => d.Languages.FirstOrDefault(l => l.Language == x.LanguageId) is { } l && SameCode(x.HarnessCode, l.Harness)
                                       && x.Template == TemplateOf(d, l) && SameRules(x.Blanks, d.Type == ProblemType.FillBlanks ? l.Blanks : null));
    }

    private static void SyncLanguages(Problem problem, ProblemDraft draft)
    {
        problem.Languages.RemoveAll(l => draft.Languages.All(d => d.Language != l.LanguageId));
        foreach (var d in draft.Languages)
        {
            var language = problem.Languages.FirstOrDefault(l => l.LanguageId == d.Language);
            if (language is null)
            {
                language = new ProblemLanguage { LanguageId = d.Language };
                problem.Languages.Add(language);
            }
            language.StarterCode = Norm(d.Starter ?? "");
            language.HarnessCode = Blank(d.Harness);
            language.ReferenceSolution = Blank(d.Solution);
            language.Template = TemplateOf(draft, d);
            ContentImporter.SyncBlanks(language, draft.Type == ProblemType.FillBlanks ? Rules(d.Blanks) : null);
        }
    }

    /// <summary>Position by position, so unchanged tests keep their ids.</summary>
    private static void SyncTests(Problem problem, ProblemDraft draft)
    {
        var tests = problem.TestCases.OrderBy(t => t.SortOrder).ThenBy(t => t.TestCaseId).ToList();
        var digits = Math.Max(2, draft.Tests.Count.ToString().Length);
        for (var i = 0; i < draft.Tests.Count; i++)
        {
            var source = draft.Tests[i];
            var test = i < tests.Count ? tests[i] : null;
            if (test is null)
            {
                test = new TestCase();
                problem.TestCases.Add(test);
            }
            test.SortOrder = i + 1;
            test.Name = (i + 1).ToString().PadLeft(digits, '0');
            test.Input = Norm(source.Input);
            test.ExpectedOutput = source.ExpectedOutput is null ? null : Norm(source.ExpectedOutput);
            test.IsSample = source.IsSample;
            test.Weight = source.Weight;
            test.CompareMode = draft.CompareMode;
            test.FloatEpsilon = draft.CompareMode == CompareMode.FloatTolerance ? 1e-6 : null;
        }
        foreach (var extra in tests.Skip(draft.Tests.Count)) problem.TestCases.Remove(extra);
    }

    /// <summary>Only fill-in problems keep a template.</summary>
    private static string? TemplateOf(ProblemDraft d, LanguageDraft l) =>
        d.Type == ProblemType.FillBlanks && !string.IsNullOrWhiteSpace(l.Template) ? Norm(l.Template) : null;

    /// <summary>Rules as stored: "no rule and no hint" isn't kept.</summary>
    private static List<BlankSpec> Rules(IReadOnlyList<BlankSpec>? blanks) =>
        (blanks ?? []).Where(b => b.Match != BlankMatchMode.None || !string.IsNullOrWhiteSpace(b.Hint))
            .Select(b => new BlankSpec(b.No, b.Match, string.IsNullOrWhiteSpace(b.Pattern) || b.Match == BlankMatchMode.None ? null : b.Pattern,
                string.IsNullOrWhiteSpace(b.Hint) ? null : b.Hint.Trim()))
            .OrderBy(b => b.No).ToList();

    /// <summary>The answer rules (hints are wording, not judging).</summary>
    private static bool SameRules(List<Blank> stored, IReadOnlyList<BlankSpec>? edited) =>
        stored.Where(b => b.MatchMode != BlankMatchMode.None).OrderBy(b => b.BlankNo).Select(b => (b.BlankNo, b.MatchMode, b.AcceptedPattern))
            .SequenceEqual(Rules(edited).Where(b => b.Match != BlankMatchMode.None).Select(b => (b.No, b.Match, b.Pattern)));

    private Task<bool> HasSubmissionsAsync(int problemId, CancellationToken ct) => db.Submissions.AnyAsync(s => s.ProblemId == problemId, ct);

    private static ProblemAccess AccessOf(Problem p, int teacherId) =>
        p.ExternalKey is not null ? ProblemAccess.Bundled
        : p.CreatedBy == teacherId ? ProblemAccess.Editable
        : ProblemAccess.NotYours;

    private static string Norm(string text) => text.Replace("\r\n", "\n");
    private static string? Blank(string? code) => string.IsNullOrWhiteSpace(code) ? null : Norm(code);
    /// <summary>Harness/solution: stored as <see cref="Blank"/> stores them (empty = none).</summary>
    private static bool SameCode(string? stored, string? edited) => stored == Blank(edited);

    /// <summary>Expected output: null stays null (run-only test); text is compared with normalised line endings.</summary>
    private static bool SameText(string? stored, string? edited) => stored == (edited is null ? null : Norm(edited));

    private static AccountException NotFound() => new(ErrorCodes.NotFound, "That problem was not found.", 404);
    private static AccountException Invalid(string message) => new(ErrorCodes.InvalidRequest, message);
}
