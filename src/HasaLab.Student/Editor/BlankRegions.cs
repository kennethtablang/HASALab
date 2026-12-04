using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace HasaLab.Student.Editor;

/// <summary>One editable blank of a fill-in template, between two anchors that follow the text as the student types.</summary>
public sealed class BlankRegion(int no, TextAnchor start, TextAnchor end, string? hint)
{
    public int No { get; } = no;
    public string? Hint { get; } = hint;
    public int StartOffset => start.Offset;
    public int EndOffset => Math.Max(start.Offset, end.Offset);
    public int Length => EndOffset - StartOffset;

    /// <summary>The caret is in (or at either edge of) this blank.</summary>
    public bool Contains(int offset) => offset >= StartOffset && offset <= EndOffset;
}

/// <summary>
/// A fill-in-the-blank document (§6.2): the teacher's template with the code outside the blanks locked. AvalonEdit asks
/// this provider before every edit, so typing, pasting, deleting and drag-and-drop only change text inside a blank.
/// </summary>
/// <remarks>
/// Each blank is a pair of anchors: the start stays before text typed at it and the end moves after it, so an empty blank
/// grows as the student types. Both survive deletions, so a blank emptied completely can be filled again.
/// The Hub never trusts the locked code from here: it fills the answers into its own copy of the template.
/// </remarks>
public sealed partial class BlankRegions : IReadOnlySectionProvider
{
    [GeneratedRegex(@"\{\{blank:(\d+)\}\}")]
    private static partial Regex Marker();

    private readonly List<BlankRegion> _blanks;

    private BlankRegions(TextDocument document, List<BlankRegion> blanks)
    {
        Document = document;
        _blanks = blanks;
    }

    public TextDocument Document { get; }
    public IReadOnlyList<BlankRegion> Blanks => _blanks;

    /// <summary>The template with <paramref name="answers"/> in its blanks (missing ones empty), ready to edit.</summary>
    public static BlankRegions Create(string template, IReadOnlyDictionary<int, string>? answers, IReadOnlyDictionary<int, string>? hints = null)
    {
        template = template.Replace("\r\n", "\n");
        var text = new StringBuilder();
        var spans = new List<(int No, int Start, int End)>();
        var at = 0;
        foreach (Match m in Marker().Matches(template))
        {
            text.Append(template, at, m.Index - at);
            var no = int.Parse(m.Groups[1].Value);
            var answer = answers is not null && answers.TryGetValue(no, out var a) ? a.Replace("\r\n", "\n") : "";
            spans.Add((no, text.Length, text.Length + answer.Length));
            text.Append(answer);
            at = m.Index + m.Length;
        }
        text.Append(template, at, template.Length - at);

        var document = new TextDocument(text.ToString());
        var blanks = spans.Select(s =>
        {
            var start = document.CreateAnchor(s.Start);
            start.MovementType = AnchorMovementType.BeforeInsertion;
            start.SurviveDeletion = true;
            var end = document.CreateAnchor(s.End);
            end.MovementType = AnchorMovementType.AfterInsertion;
            end.SurviveDeletion = true;
            return new BlankRegion(s.No, start, end, hints is not null && hints.TryGetValue(s.No, out var h) ? h : null);
        }).ToList();
        document.UndoStack.ClearAll();
        return new BlankRegions(document, blanks);
    }

    /// <summary>What the student typed in each blank.</summary>
    public Dictionary<int, string> Answers() =>
        _blanks.ToDictionary(b => b.No, b => Document.GetText(b.StartOffset, b.Length));

    public bool AllEmpty => _blanks.All(b => string.IsNullOrWhiteSpace(Document.GetText(b.StartOffset, b.Length)));

    public BlankRegion? At(int offset) => _blanks.FirstOrDefault(b => b.Contains(offset));

    /// <summary>The next blank after the caret (wrapping), for Tab; the previous one for Shift+Tab.</summary>
    public BlankRegion? Next(int offset, bool backwards)
    {
        if (_blanks.Count == 0) return null;
        var current = At(offset);   // blanks are in document order and never touch
        if (backwards)
        {
            var before = current?.StartOffset ?? offset;
            return _blanks.LastOrDefault(b => b.EndOffset < before) ?? _blanks[^1];
        }
        var after = current?.EndOffset ?? offset;
        return _blanks.FirstOrDefault(b => b.StartOffset > after) ?? _blanks[0];
    }

    // ── IReadOnlySectionProvider ──────────────────────────────────────────────────────────

    public bool CanInsert(int offset) => _blanks.Any(b => b.Contains(offset));

    public IEnumerable<ISegment> GetDeletableSegments(ISegment segment)
    {
        foreach (var b in _blanks)
        {
            var start = Math.Max(segment.Offset, b.StartOffset);
            var end = Math.Min(segment.EndOffset, b.EndOffset);
            if (end > start) yield return new TextSegment { StartOffset = start, EndOffset = end };
            else if (segment.Length == 0 && b.Contains(segment.Offset)) yield return new TextSegment { StartOffset = segment.Offset, Length = 0 };
        }
    }
}

/// <summary>Draws each blank as a tinted box (an empty blank as a small slot), under the text.</summary>
public sealed class BlankRenderer(TextView textView) : IBackgroundRenderer
{
    private BlankRegions? _regions;

    public Brush Fill { get; set; } = new SolidColorBrush(Color.FromArgb(0x30, 0x14, 0xB8, 0xA6));
    public Pen Border { get; set; } = new(new SolidColorBrush(Color.FromRgb(0x14, 0xB8, 0xA6)), 1);

    public BlankRegions? Regions
    {
        get => _regions;
        set
        {
            _regions = value;
            textView.InvalidateLayer(Layer);
        }
    }

    // The Selection layer: above the current-line highlight (which would hide the caret's blank), still under the
    // selection and the text.
    public KnownLayer Layer => KnownLayer.Selection;

    public void Draw(TextView view, DrawingContext drawingContext)
    {
        if (_regions is null || view.Document != _regions.Document || !view.VisualLinesValid) return;
        foreach (var blank in _regions.Blanks)
        {
            if (blank.Length > 0)
            {
                var builder = new BackgroundGeometryBuilder { AlignToWholePixels = true, CornerRadius = 3, BorderThickness = 1 };
                builder.AddSegment(view, new TextSegment { StartOffset = blank.StartOffset, Length = blank.Length });
                if (builder.CreateGeometry() is { } geometry) drawingContext.DrawGeometry(Fill, Border, geometry);
                continue;
            }

            // An empty blank takes no room in the text: draw a slot over the space before it.
            var location = view.Document.GetLocation(blank.StartOffset);
            if (view.GetVisualLine(location.Line) is null) continue;
            var top = view.GetVisualPosition(new TextViewPosition(location), VisualYPosition.LineTop) - view.ScrollOffset;
            var width = Math.Max(8, view.WideSpaceWidth * 1.6);
            var rect = new Rect(top.X - width * 0.6, top.Y + 1, width, Math.Max(4, view.DefaultLineHeight - 2));
            drawingContext.DrawRoundedRectangle(Fill, Border, rect, 3, 3);
        }
    }
}
