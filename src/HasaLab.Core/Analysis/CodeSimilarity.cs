using HasaLab.Core.Enums;

namespace HasaLab.Core.Analysis;

/// <summary>
/// FR-T-22: how alike two programs are once the things a copier changes are gone. Code is turned into tokens with
/// comments and whitespace dropped, every name replaced by <c>ID</c>, every string by <c>STR</c> and every number by
/// <c>NUM</c> (keywords and operators stay), so renaming variables, rewording comments or reformatting doesn't hide a
/// copy. The token stream is fingerprinted (5-token windows, winnowed) and two programs are compared on the
/// fingerprints they share. Fingerprints that come from the starter code everyone was given are left out.
/// </summary>
public static class CodeSimilarity
{
    public const int GramSize = 5;
    public const int WindowSize = 4;

    /// <summary>Programs with fewer fingerprints than this (after the starter code is removed) aren't compared: every correct "Hello" looks the same.</summary>
    public const int MinimumFingerprints = 12;

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        // C, C++, C#, Java
        "auto", "break", "case", "char", "const", "continue", "default", "do", "double", "else", "enum", "extern", "float", "for", "goto",
        "if", "int", "long", "register", "return", "short", "signed", "sizeof", "static", "struct", "switch", "typedef", "union",
        "unsigned", "void", "volatile", "while", "bool", "class", "delete", "new", "private", "protected", "public", "template", "this",
        "throw", "try", "catch", "virtual", "namespace", "using", "true", "false", "nullptr", "null", "string", "var", "foreach", "in",
        "out", "ref", "readonly", "abstract", "interface", "extends", "implements", "import", "package", "final", "super", "boolean",
        "byte", "instanceof", "override", "base", "is", "as", "get", "set", "decimal", "object", "record", "yield", "async", "await",
        // Python
        "def", "elif", "lambda", "pass", "None", "True", "False", "and", "or", "not", "from", "global", "nonlocal", "with", "assert",
        "del", "except", "finally", "raise", "self",
        // PHP, JavaScript
        "function", "echo", "print", "let", "of", "typeof", "undefined", "array", "elseif", "endif", "endwhile", "endfor", "foreach",
        "const", "export", "require", "include",
    };

    private static readonly string[] TwoCharOperators = ["==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=", "->", "::", "<<", ">>", "=>", "**", "//"];

    /// <summary>The normalised tokens of a program.</summary>
    public static IReadOnlyList<string> Tokenize(string code, LanguageId language)
    {
        var tokens = new List<string>();
        var hashComments = language is LanguageId.Python or LanguageId.Php;
        var preprocessor = language is LanguageId.C or LanguageId.Cpp or LanguageId.CSharp;
        var i = 0;
        var atLineStart = true;
        while (i < code.Length)
        {
            var c = code[i];
            if (c == '\n') { atLineStart = true; i++; continue; }
            if (char.IsWhiteSpace(c)) { i++; continue; }

            // Preprocessor lines (#include, #define, #region): the same for everyone.
            if (preprocessor && atLineStart && c == '#') { i = LineEnd(code, i); continue; }
            atLineStart = false;

            // Comments.
            if (c == '/' && Next(code, i) == '/' && language != LanguageId.Python) { i = LineEnd(code, i); continue; }
            if (c == '/' && Next(code, i) == '*' && language != LanguageId.Python)
            {
                var end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? code.Length : end + 2;
                continue;
            }
            if (c == '#' && hashComments) { i = LineEnd(code, i); continue; }

            // String prefixes belong to the string: Python f"…", r'…', b"…"; C# $"…", @"…".
            if (StringPrefixLength(code, i, language) is var prefix and > 0)
            {
                i += prefix;
                c = code[i];
            }

            // Strings (Python triple quotes, JS template literals, escapes).
            if (c is '"' or '\'' or '`')
            {
                if (language == LanguageId.Python && i + 2 < code.Length && code[i + 1] == c && code[i + 2] == c)
                {
                    var close = code.IndexOf(new string(c, 3), i + 3, StringComparison.Ordinal);
                    i = close < 0 ? code.Length : close + 3;
                }
                else
                {
                    i++;
                    while (i < code.Length && code[i] != c && code[i] != '\n')
                        i += code[i] == '\\' ? 2 : 1;
                    i++;
                }
                tokens.Add("STR");
                continue;
            }

            // Numbers.
            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < code.Length && char.IsAsciiDigit(code[i + 1])))
            {
                while (i < code.Length && (char.IsAsciiLetterOrDigit(code[i]) || code[i] is '.' or '_')) i++;
                tokens.Add("NUM");
                continue;
            }

            // Names and keywords (PHP variables included).
            if (char.IsLetter(c) || c is '_' or '$')
            {
                var start = i;
                i++;
                while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_')) i++;
                var word = code[start..i];
                tokens.Add(Keywords.Contains(word) ? word : "ID");
                continue;
            }

            // Operators and punctuation.
            if (i + 1 < code.Length && Array.IndexOf(TwoCharOperators, code.Substring(i, 2)) >= 0)
            {
                tokens.Add(code.Substring(i, 2));
                i += 2;
                continue;
            }
            tokens.Add(c.ToString());
            i++;
        }
        return tokens;
    }

    /// <summary>The program's fingerprints: hashes of every 5-token window, winnowed (the smallest of each 4 in a row).</summary>
    public static HashSet<ulong> Fingerprints(string code, LanguageId language)
    {
        var tokens = Tokenize(code, language);
        var grams = new List<ulong>();
        for (var i = 0; i + GramSize <= tokens.Count; i++)
        {
            var hash = 14695981039346656037UL;   // FNV-1a over the window
            for (var j = i; j < i + GramSize; j++)
            {
                foreach (var ch in tokens[j]) hash = (hash ^ ch) * 1099511628211UL;
                hash = (hash ^ 0x1F) * 1099511628211UL;
            }
            grams.Add(hash);
        }
        var result = new HashSet<ulong>();
        if (grams.Count <= WindowSize)
        {
            result.UnionWith(grams);
            return result;
        }
        for (var i = 0; i + WindowSize <= grams.Count; i++)
        {
            var min = grams[i];
            for (var j = i + 1; j < i + WindowSize; j++) if (grams[j] < min) min = grams[j];
            result.Add(min);
        }
        return result;
    }

    /// <summary>
    /// How much of the smaller program also appears in the other (0–1), after removing <paramref name="shared"/> (the
    /// starter code's fingerprints). Null when either program is too short to judge.
    /// </summary>
    public static double? Compare(IReadOnlySet<ulong> a, IReadOnlySet<ulong> b, IReadOnlySet<ulong>? shared = null)
    {
        var left = shared is null ? a : a.Where(h => !shared.Contains(h)).ToHashSet();
        var right = shared is null ? b : b.Where(h => !shared.Contains(h)).ToHashSet();
        if (left.Count < MinimumFingerprints || right.Count < MinimumFingerprints) return null;
        var common = left.Count <= right.Count ? left.Count(right.Contains) : right.Count(left.Contains);
        return (double)common / Math.Min(left.Count, right.Count);
    }

    private static int StringPrefixLength(string code, int i, LanguageId language)
    {
        var length = 0;
        while (length < 2 && i + length < code.Length)
        {
            var ch = code[i + length];
            var isPrefix = language switch
            {
                LanguageId.Python => ch is 'f' or 'F' or 'r' or 'R' or 'b' or 'B' or 'u' or 'U',
                LanguageId.CSharp => ch is '$' or '@',
                _ => false,
            };
            if (!isPrefix) break;
            length++;
        }
        if (length == 0 || i + length >= code.Length || code[i + length] is not ('"' or '\'')) return 0;
        if (i > 0 && (char.IsLetterOrDigit(code[i - 1]) || code[i - 1] == '_')) return 0;   // part of a longer name
        return length;
    }

    private static char Next(string code, int i) => i + 1 < code.Length ? code[i + 1] : '\0';

    private static int LineEnd(string code, int i)
    {
        var end = code.IndexOf('\n', i);
        return end < 0 ? code.Length : end;
    }
}
