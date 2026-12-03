using System.Text.RegularExpressions;

namespace HasaLab.Judge.Diagnostics;

/// <summary>One line of compiler output, with the source line it points at (if any).</summary>
public sealed record CompilerMessage(string Text, int? Line);

/// <summary>
/// Finds line numbers in compiler output so editors can make them clickable (§4.1).
/// Handles gcc/g++ (<c>main.c:3:5:</c>), javac (<c>Main.java:3:</c>), Roslyn (<c>main.cs(3,5):</c>),
/// Python (<c>File "main.py", line 3</c>), PHP (<c>on line 3</c>) and Node (<c>main.js:3</c>).
/// </summary>
public static partial class CompilerMessageParser
{
    [GeneratedRegex(@"(?:^|[\s""'/\\])(?:main\.(?:c|cpp|cs|py|php|js)|Main\.java)(?:"",\s*line\s+|[:(])(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex FileAndLine();

    [GeneratedRegex(@"\bon line (\d+)\b")]
    private static partial Regex PhpLine();

    public static IReadOnlyList<CompilerMessage> Parse(string output)
    {
        if (string.IsNullOrEmpty(output)) return [];
        return output.Replace("\r\n", "\n").Split('\n')
            .Select(text => new CompilerMessage(text, FindLine(text)))
            .ToList();
    }

    private static int? FindLine(string text)
    {
        var m = FileAndLine().Match(text);
        if (!m.Success) m = PhpLine().Match(text);
        return m.Success && int.TryParse(m.Groups[1].Value, out var line) && line > 0 ? line : null;
    }
}
