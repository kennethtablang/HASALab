using System.Text;
using System.Text.RegularExpressions;
using HasaLab.Core.Enums;

namespace HasaLab.Judge.Assembly;

/// <summary>Accepted-answer rule for one fill-in blank (§6.2, §14.2 Blank).</summary>
public sealed record BlankRule(int BlankNo, BlankMatchMode MatchMode, string? AcceptedPattern);

/// <summary>The program that is actually compiled, and where the student's part starts in it.</summary>
/// <param name="StudentLineOffset">Lines that precede the student's code (0 when it comes first), for mapping compiler line numbers back.</param>
public sealed record AssembledSource(string Code, int StudentLineOffset);

/// <summary>
/// Template ⊕ student code / blanks ⊕ harness (§13.1 step 1, §13.4).
/// </summary>
public static partial class SourceAssembler
{
    [GeneratedRegex(@"\{\{blank:(\d+)\}\}")]
    private static partial Regex BlankMarker();

    [GeneratedRegex(@"\Gpublic\s+(?=(?:(?:abstract|final|sealed|non-sealed|strictfp|static)\s+)*(?:class|interface|enum|record)\b)")]
    private static partial Regex JavaPublicTopLevel();

    [GeneratedRegex(@"\?>\s*$")]
    private static partial Regex PhpCloseTag();

    [GeneratedRegex(@"^\s*<\?php\b")]
    private static partial Regex PhpOpenTag();

    /// <summary>Blank numbers in the order they appear in a fill-in template.</summary>
    public static IReadOnlyList<int> FindBlanks(string template) =>
        BlankMarker().Matches(template).Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToList();

    /// <summary>Substitutes each <c>{{blank:n}}</c> with the student's answer (missing answers become empty).</summary>
    public static string FillBlanks(string template, IReadOnlyDictionary<int, string> answers) =>
        BlankMarker().Replace(template, m =>
            answers.TryGetValue(int.Parse(m.Groups[1].Value), out var a) ? a : "");

    /// <summary>Every <c>{{blank:n}}</c> marker in a template, in order (repeats included): number, position and length.</summary>
    public static IReadOnlyList<(int No, int Index, int Length)> BlankMarkers(string template) =>
        BlankMarker().Matches(template).Select(m => (int.Parse(m.Groups[1].Value), m.Index, m.Length)).ToList();

    /// <summary>
    /// What's wrong with a fill-in template's blanks, for the teacher, or null when they're fine: at least one blank,
    /// each number once, and some code between two blanks (otherwise answers can't be told apart).
    /// </summary>
    public static string? CheckTemplate(string template)
    {
        var markers = BlankMarkers(template);
        if (markers.Count == 0) return "has no blanks: mark each one with {{blank:1}}, {{blank:2}}, …";
        if (markers.GroupBy(m => m.No).FirstOrDefault(g => g.Count() > 1) is { } twice) return $"uses {{{{blank:{twice.Key}}}}} twice: number each blank once";
        for (var i = 1; i < markers.Count; i++)
            if (markers[i].Index == markers[i - 1].Index + markers[i - 1].Length)
                return $"has blanks {markers[i - 1].No} and {markers[i].No} touching: put some code between them";
        return null;
    }

    /// <summary>
    /// Reads the answers back from a filled-in program (the reference solution, §6.2): the template's code outside the
    /// blanks must match exactly (line endings aside). Null when it doesn't fit the template.
    /// </summary>
    public static IReadOnlyDictionary<int, string>? TryExtractAnswers(string template, string filled)
    {
        template = template.Replace("\r\n", "\n");
        filled = filled.Replace("\r\n", "\n");
        var markers = BlankMarkers(template);
        var pattern = new StringBuilder("^");
        var at = 0;
        foreach (var (no, index, length) in markers)
        {
            pattern.Append(Regex.Escape(template[at..index])).Append($@"(?<b{no}>[\s\S]*?)");
            at = index + length;
        }
        pattern.Append(Regex.Escape(template[at..])).Append("$");
        try
        {
            var match = Regex.Match(filled, pattern.ToString(), RegexOptions.None, TimeSpan.FromSeconds(1));
            if (!match.Success) return null;
            return markers.DistinctBy(m => m.No).ToDictionary(m => m.No, m => match.Groups[$"b{m.No}"].Value);
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;   // a repeated blank number (two groups with one name is allowed, but be safe)
        }
    }

    /// <summary>A student's blank answers as stored in Submission.SourceCode (§14.2: "serialized blanks (JSON)").</summary>
    public static string SerializeAnswers(IReadOnlyDictionary<int, string> answers) =>
        System.Text.Json.JsonSerializer.Serialize(answers.OrderBy(a => a.Key).ToDictionary(a => a.Key.ToString(), a => a.Value));

    /// <summary>The inverse of <see cref="SerializeAnswers"/>; null when the text isn't a blank-answers object.</summary>
    public static Dictionary<int, string>? ParseAnswers(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith('{')) return null;
        try
        {
            var raw = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (raw is null) return null;
            var answers = new Dictionary<int, string>();
            foreach (var (key, value) in raw)
            {
                if (!int.TryParse(key, out var no)) return null;
                answers[no] = value ?? "";
            }
            return answers;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Appends the hidden harness after the student's code (language-agnostic).</summary>
    public static AssembledSource Assemble(string studentCode, string? harness)
    {
        if (string.IsNullOrWhiteSpace(harness)) return new AssembledSource(studentCode, 0);
        var code = studentCode.TrimEnd() + "\n\n" + harness.TrimEnd() + "\n";
        return new AssembledSource(code, 0);
    }

    /// <summary>
    /// Appends the hidden harness after the student's code. The student's code comes first, so
    /// compiler line numbers still point at the student's own lines. Per-language fix-ups:
    /// <list type="bullet">
    /// <item>Java: one file may hold only one public type (the harness's <c>Main</c>), so <c>public</c> is
    /// removed from the student's top-level types. Students can write Java the way they were taught.</item>
    /// <item>PHP: the student's closing <c>?&gt;</c> is dropped and the harness's own <c>&lt;?php</c> is
    /// removed, so the harness stays in PHP mode.</item>
    /// </list>
    /// </summary>
    public static AssembledSource Assemble(LanguageId language, string studentCode, string? harness)
    {
        if (string.IsNullOrWhiteSpace(harness)) return new AssembledSource(studentCode, 0);

        switch (language)
        {
            case LanguageId.Java:
                studentCode = StripJavaTopLevelPublic(studentCode);
                break;
            case LanguageId.Php:
                studentCode = PhpCloseTag().Replace(studentCode, "");
                if (!PhpOpenTag().IsMatch(studentCode)) studentCode = "<?php " + studentCode;
                harness = PhpOpenTag().Replace(harness, "");
                break;
        }
        return Assemble(studentCode, harness);
    }

    /// <summary>
    /// Removes <c>public</c> from top-level (brace depth 0) class/interface/enum/record declarations,
    /// skipping strings, character literals and comments. Line structure is unchanged.
    /// </summary>
    public static string StripJavaTopLevelPublic(string code)
    {
        var sb = new StringBuilder(code.Length);
        var depth = 0;
        var i = 0;
        while (i < code.Length)
        {
            var c = code[i];
            if (c == '/' && i + 1 < code.Length && code[i + 1] == '/')
            {
                var end = code.IndexOf('\n', i);
                end = end < 0 ? code.Length : end;
                sb.Append(code, i, end - i);
                i = end;
            }
            else if (c == '/' && i + 1 < code.Length && code[i + 1] == '*')
            {
                var end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? code.Length : end + 2;
                sb.Append(code, i, end - i);
                i = end;
            }
            else if (c is '"' or '\'')
            {
                var start = i;
                if (c == '"' && code.AsSpan(i).StartsWith("\"\"\""))
                {
                    var end = code.IndexOf("\"\"\"", i + 3, StringComparison.Ordinal);
                    i = end < 0 ? code.Length : end + 3;
                }
                else
                {
                    i++;
                    while (i < code.Length && code[i] != c && code[i] != '\n')
                        i += code[i] == '\\' ? 2 : 1;
                    i = Math.Min(i + 1, code.Length);
                }
                sb.Append(code, start, i - start);
            }
            else if (c == '{') { depth++; sb.Append(c); i++; }
            else if (c == '}') { depth = Math.Max(0, depth - 1); sb.Append(c); i++; }
            else if (depth == 0 && c == 'p' && (i == 0 || !char.IsLetterOrDigit(code[i - 1]) && code[i - 1] != '_')
                     && JavaPublicTopLevel().Match(code, i) is { Success: true } m)
            {
                i += m.Length;   // drop "public " (the rest of the declaration is copied as usual)
            }
            else { sb.Append(c); i++; }
        }
        return sb.ToString();
    }

    /// <summary>
    /// Checks the optional per-blank answer rules. Returns the blank numbers that fail; any failure
    /// gives the Blank Rule Failed (BLK) verdict without running the tests.
    /// </summary>
    public static IReadOnlyList<int> CheckBlankRules(IEnumerable<BlankRule> rules, IReadOnlyDictionary<int, string> answers)
    {
        var failed = new List<int>();
        foreach (var rule in rules)
        {
            var answer = (answers.TryGetValue(rule.BlankNo, out var a) ? a : "").Trim();
            var pattern = rule.AcceptedPattern ?? "";
            var ok = rule.MatchMode switch
            {
                BlankMatchMode.None => true,
                BlankMatchMode.Exact => answer == pattern.Trim(),
                BlankMatchMode.CaseInsensitive => string.Equals(answer, pattern.Trim(), StringComparison.OrdinalIgnoreCase),
                BlankMatchMode.Regex => MatchesRegex(answer, pattern),
                _ => false,
            };
            if (!ok) failed.Add(rule.BlankNo);
        }
        return failed;
    }

    private static bool MatchesRegex(string answer, string pattern)
    {
        try
        {
            // Teacher-authored pattern, anchored; the timeout guards against catastrophic backtracking.
            return Regex.IsMatch(answer, $"^(?:{pattern})$", RegexOptions.None, TimeSpan.FromMilliseconds(250));
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
