using System.Globalization;
using HasaLab.Core.Abstractions;
using HasaLab.Core.Enums;

namespace HasaLab.Judge.Comparers;

/// <summary>Byte-for-byte after normalizing line endings.</summary>
public sealed class ExactComparer : IOutputComparer
{
    public bool Matches(string expected, string actual) =>
        Text.NormalizeNewlines(expected) == Text.NormalizeNewlines(actual);
}

/// <summary>Trailing spaces per line and trailing blank lines ignored (the default mode).</summary>
public sealed class TrailingWhitespaceComparer(StringComparison comparison = StringComparison.Ordinal) : IOutputComparer
{
    public bool Matches(string expected, string actual) =>
        string.Equals(Text.TrimTrailing(expected), Text.TrimTrailing(actual), comparison);
}

/// <summary>All whitespace collapsed: outputs match when their whitespace-separated tokens match.</summary>
public sealed class AllWhitespaceComparer : IOutputComparer
{
    public bool Matches(string expected, string actual) =>
        Text.Tokens(expected).SequenceEqual(Text.Tokens(actual), StringComparer.Ordinal);
}

/// <summary>Numeric tokens compared within ε (absolute or relative); other tokens exactly.</summary>
public sealed class FloatToleranceComparer(double epsilon) : IOutputComparer
{
    public bool Matches(string expected, string actual)
    {
        var e = Text.Tokens(expected);
        var a = Text.Tokens(actual);
        if (e.Length != a.Length) return false;
        for (var i = 0; i < e.Length; i++)
        {
            if (TryNumber(e[i], out var x) && TryNumber(a[i], out var y))
            {
                var diff = Math.Abs(x - y);
                if (diff > epsilon && diff > epsilon * Math.Max(Math.Abs(x), Math.Abs(y))) return false;
            }
            else if (!string.Equals(e[i], a[i], StringComparison.Ordinal)) return false;
        }
        return true;
    }

    private static bool TryNumber(string s, out double value) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
}

public static class OutputComparer
{
    public const double DefaultEpsilon = 1e-6;

    private static readonly IOutputComparer Exact = new ExactComparer();
    private static readonly IOutputComparer Trailing = new TrailingWhitespaceComparer();
    private static readonly IOutputComparer CaseInsensitive = new TrailingWhitespaceComparer(StringComparison.OrdinalIgnoreCase);
    private static readonly IOutputComparer AllWhitespace = new AllWhitespaceComparer();

    public static IOutputComparer For(CompareMode mode, double? epsilon = null) => mode switch
    {
        CompareMode.Exact => Exact,
        CompareMode.IgnoreTrailingWhitespace => Trailing,
        CompareMode.IgnoreAllWhitespace => AllWhitespace,
        CompareMode.CaseInsensitive => CaseInsensitive,
        CompareMode.FloatTolerance => new FloatToleranceComparer(epsilon ?? DefaultEpsilon),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };
}

internal static class Text
{
    public static string NormalizeNewlines(string s) => s.Replace("\r\n", "\n").Replace('\r', '\n');

    public static string TrimTrailing(string s)
    {
        var lines = NormalizeNewlines(s).Split('\n').Select(l => l.TrimEnd(' ', '\t'));
        return string.Join('\n', lines).TrimEnd('\n');
    }

    public static string[] Tokens(string s) =>
        s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
