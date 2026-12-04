using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace HasaLab.Student.Views;

/// <summary>
/// Renders a problem statement (FR-S-06) from the Markdown subset the problem bank uses: headings, paragraphs,
/// bullet and numbered lists (nested by indentation), tables, fenced code blocks, <c>`code`</c>, <b>**bold**</b>
/// and <i>*italic*</i>. Colours come from the theme (DynamicResource), so light/dark switching just works.
/// Use: <c>&lt;FlowDocumentScrollViewer views:MarkdownView.Markdown="{Binding …}" /&gt;</c>.
/// </summary>
public static partial class MarkdownView
{
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.RegisterAttached(
        "Markdown", typeof(string), typeof(MarkdownView), new PropertyMetadata(null, OnMarkdownChanged));

    public static string? GetMarkdown(DependencyObject d) => (string?)d.GetValue(MarkdownProperty);
    public static void SetMarkdown(DependencyObject d, string? value) => d.SetValue(MarkdownProperty, value);

    private static void OnMarkdownChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FlowDocumentScrollViewer viewer) viewer.Document = Render((string?)e.NewValue ?? "");
    }

    [GeneratedRegex(@"^(\s*)([-*]|\d+\.)\s+(.*)$")]
    private static partial Regex ListItem();

    [GeneratedRegex(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$")]
    private static partial Regex TableSeparator();

    [GeneratedRegex(@"(`[^`]+`|\*\*[^*]+\*\*|(?<![*\w])\*[^*\s][^*]*\*(?![*\w]))")]
    private static partial Regex InlineToken();

    public static FlowDocument Render(string markdown)
    {
        var doc = new FlowDocument
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14,
            LineHeight = 22,
            PagePadding = new Thickness(0),
            TextAlignment = TextAlignment.Left,
        };
        doc.SetResourceReference(FlowDocument.ForegroundProperty, "Ink");

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var paragraph = new List<string>();

        void FlushParagraph()
        {
            if (paragraph.Count == 0) return;
            var p = new Paragraph { Margin = new Thickness(0, 0, 0, 10) };
            AddInlines(p.Inlines, string.Join(" ", paragraph.Select(l => l.Trim())));
            doc.Blocks.Add(p);
            paragraph.Clear();
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.Trim();

            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal); i++) code.Add(lines[i]);
                doc.Blocks.Add(CodeBlock(code));
                continue;
            }
            if (trimmed.Length == 0)
            {
                FlushParagraph();
                continue;
            }
            if (trimmed.StartsWith('#'))
            {
                FlushParagraph();
                var level = trimmed.TakeWhile(c => c == '#').Count();
                doc.Blocks.Add(Heading(trimmed[level..].Trim(), level));
                continue;
            }
            if (trimmed.StartsWith('|') && i + 1 < lines.Length && TableSeparator().IsMatch(lines[i + 1]))
            {
                FlushParagraph();
                var rows = new List<string> { trimmed };
                for (i += 2; i < lines.Length && lines[i].Trim().StartsWith('|'); i++) rows.Add(lines[i].Trim());
                i--;
                doc.Blocks.Add(Table(rows));
                continue;
            }
            if (ListItem().IsMatch(line))
            {
                FlushParagraph();
                var items = new List<string>();
                for (; i < lines.Length && (ListItem().IsMatch(lines[i]) || (lines[i].StartsWith("  ") && lines[i].Trim().Length > 0 && items.Count > 0)); i++)
                    items.Add(lines[i]);
                i--;
                doc.Blocks.Add(BuildList(items, 0, out _));
                continue;
            }
            paragraph.Add(line);
        }
        FlushParagraph();
        return doc;
    }

    private static Block Heading(string text, int level)
    {
        var p = new Paragraph
        {
            FontSize = level switch { 1 => 20, 2 => 16, _ => 14 },
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, level <= 2 ? 14 : 10, 0, 6),
        };
        AddInlines(p.Inlines, text);
        return p;
    }

    private static Block CodeBlock(IEnumerable<string> lines)
    {
        var p = new Paragraph
        {
            FontFamily = (FontFamily)Application.Current.FindResource("CodeFont"),
            FontSize = 13,
            LineHeight = 19,
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 2, 0, 12),
            BorderThickness = new Thickness(1),
        };
        p.SetResourceReference(Block.BackgroundProperty, "SurfaceSunken");
        p.SetResourceReference(Block.BorderBrushProperty, "Line");
        var first = true;
        foreach (var line in lines)
        {
            if (!first) p.Inlines.Add(new LineBreak());
            p.Inlines.Add(new Run(line));
            first = false;
        }
        return p;
    }

    /// <summary>Builds a (possibly nested) list from lines starting at <paramref name="start"/>.</summary>
    private static List BuildList(IReadOnlyList<string> lines, int start, out int next)
    {
        var first = ListItem().Match(lines[start]);
        var indent = first.Groups[1].Value.Length;
        var ordered = char.IsDigit(first.Groups[2].Value[0]);
        var list = new List
        {
            MarkerStyle = ordered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
            Margin = new Thickness(0, 0, 0, 10),
            Padding = new Thickness(22, 0, 0, 0),
        };

        var i = start;
        while (i < lines.Count)
        {
            var m = ListItem().Match(lines[i]);
            if (!m.Success)
            {
                // A continuation line belongs to the previous item.
                if (list.ListItems.LastListItem?.Blocks.LastBlock is Paragraph last)
                    AddInlines(last.Inlines, " " + lines[i].Trim());
                i++;
                continue;
            }
            var itemIndent = m.Groups[1].Value.Length;
            if (itemIndent < indent) break;
            if (itemIndent > indent && list.ListItems.LastListItem is { } parent)
            {
                var child = BuildList(lines, i, out i);
                child.Margin = new Thickness(0, 2, 0, 2);
                parent.Blocks.Add(child);
                continue;
            }
            var p = new Paragraph { Margin = new Thickness(0, 0, 0, 3) };
            AddInlines(p.Inlines, m.Groups[3].Value);
            list.ListItems.Add(new ListItem(p));
            i++;
        }
        next = i;
        return list;
    }

    private static Block Table(IReadOnlyList<string> rows)
    {
        static string[] Cells(string row) => row.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray();

        var header = Cells(rows[0]);
        var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 2, 0, 12), BorderThickness = new Thickness(1, 1, 0, 0) };
        table.SetResourceReference(Block.BorderBrushProperty, "Line");
        for (var c = 0; c < header.Length; c++) table.Columns.Add(new TableColumn());

        var group = new TableRowGroup();
        table.RowGroups.Add(group);
        for (var r = 0; r < rows.Count; r++)
        {
            var cells = Cells(rows[r]);
            var row = new TableRow();
            if (r == 0) row.SetResourceReference(TableRow.BackgroundProperty, "SurfaceSunken");
            for (var c = 0; c < header.Length; c++)
            {
                var p = new Paragraph { Margin = new Thickness(0), FontWeight = r == 0 ? FontWeights.SemiBold : FontWeights.Normal };
                AddInlines(p.Inlines, c < cells.Length ? cells[c] : "");
                var cell = new TableCell(p) { Padding = new Thickness(8, 4, 8, 4), BorderThickness = new Thickness(0, 0, 1, 1) };
                cell.SetResourceReference(TableCell.BorderBrushProperty, "Line");
                row.Cells.Add(cell);
            }
            group.Rows.Add(row);
        }
        return table;
    }

    private static void AddInlines(InlineCollection inlines, string text)
    {
        var position = 0;
        foreach (Match m in InlineToken().Matches(text))
        {
            if (m.Index > position) inlines.Add(new Run(text[position..m.Index]));
            var token = m.Value;
            if (token.StartsWith('`'))
            {
                var run = new Run(token[1..^1]) { FontFamily = (FontFamily)Application.Current.FindResource("CodeFont"), FontSize = 13 };
                run.SetResourceReference(TextElement.BackgroundProperty, "BadgeNeutral");
                inlines.Add(run);
            }
            else if (token.StartsWith("**", StringComparison.Ordinal))
            {
                var bold = new Bold();
                AddInlines(bold.Inlines, token[2..^2]);
                inlines.Add(bold);
            }
            else
            {
                var italic = new Italic();
                AddInlines(italic.Inlines, token[1..^1]);
                inlines.Add(italic);
            }
            position = m.Index + m.Length;
        }
        if (position < text.Length) inlines.Add(new Run(text[position..]));
    }
}
