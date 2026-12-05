using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace HasaLab.Student.Editor;

public enum MarkerSeverity { Error, Warning, Hint }

/// <summary>Where a marker came from: the compiler/runtime (exact), HASA Mentor (AI, may be wrong) or the teacher (returned work).</summary>
public enum MarkerSource { Compiler, Runtime, Mentor, Teacher }

/// <summary>
/// A highlighted range of lines in the editor. It is anchored to the text, so it moves with the code when the
/// student inserts or deletes lines above it.
/// </summary>
public sealed class CodeMarker
{
    private readonly TextAnchor _start;
    private readonly TextAnchor _end;

    public CodeMarker(TextDocument document, int line, int endLine, MarkerSeverity severity, MarkerSource source, string title, string? detail = null)
    {
        line = Math.Clamp(line, 1, document.LineCount);
        endLine = Math.Clamp(endLine, line, document.LineCount);
        _start = document.CreateAnchor(document.GetLineByNumber(line).Offset);
        _start.MovementType = AnchorMovementType.BeforeInsertion;
        _end = document.CreateAnchor(document.GetLineByNumber(endLine).Offset);
        _end.MovementType = AnchorMovementType.BeforeInsertion;
        Severity = severity;
        Source = source;
        Title = title;
        Detail = detail;
    }

    public MarkerSeverity Severity { get; }
    public MarkerSource Source { get; }
    public string Title { get; }
    public string? Detail { get; }

    public bool IsDeleted => _start.IsDeleted || _end.IsDeleted;
    public int Line => _start.Line;
    public int EndLine => Math.Max(_start.Line, _end.Line);

    public bool Covers(int line) => !IsDeleted && line >= Line && line <= EndLine;
}

/// <summary>Colours shared by the editor layers and the result lists.</summary>
public static class MarkerColors
{
    public static Color For(MarkerSeverity s) => s switch
    {
        MarkerSeverity.Error => Color.FromRgb(0xEF, 0x44, 0x44),
        MarkerSeverity.Warning => Color.FromRgb(0xF5, 0x9E, 0x0B),
        _ => Color.FromRgb(0x38, 0xBD, 0xF8),
    };

    public static Brush Brush(MarkerSeverity s, byte alpha = 255)
    {
        var c = For(s);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        brush.Freeze();
        return brush;
    }
}

/// <summary>
/// Draws markers in the editor: a faint tint behind the affected lines and a wavy underline under their code.
/// </summary>
public sealed class CodeMarkerRenderer : IBackgroundRenderer
{
    private ObservableCollection<CodeMarker>? _markers;
    private readonly TextView _view;

    public CodeMarkerRenderer(TextView view) => _view = view;

    public KnownLayer Layer => KnownLayer.Selection;

    public ObservableCollection<CodeMarker>? Markers
    {
        get => _markers;
        set
        {
            if (_markers is not null) _markers.CollectionChanged -= OnChanged;
            _markers = value;
            if (_markers is not null) _markers.CollectionChanged += OnChanged;
            _view.InvalidateLayer(Layer);
        }
    }

    private void OnChanged(object? sender, NotifyCollectionChangedEventArgs e) => _view.InvalidateLayer(Layer);

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (_markers is not { Count: > 0 } || !textView.VisualLinesValid) return;
        var document = textView.Document;
        foreach (var visualLine in textView.VisualLines)
        {
            var lineNumber = visualLine.FirstDocumentLine.LineNumber;
            var marker = _markers.Where(m => m.Covers(lineNumber)).OrderBy(m => m.Severity).FirstOrDefault();
            if (marker is null) continue;

            var y = visualLine.VisualTop - textView.ScrollOffset.Y;
            var tint = MarkerColors.Brush(marker.Severity, 0x22);
            drawingContext.DrawRectangle(tint, null, new Rect(0, y, textView.ActualWidth, visualLine.Height));

            // Underline the code itself (from the first non-space character to the end of the line).
            var docLine = visualLine.FirstDocumentLine;
            var text = document.GetText(docLine);
            var indent = text.Length - text.TrimStart().Length;
            if (text.Trim().Length == 0) continue;
            var startX = visualLine.GetVisualPosition(indent, VisualYPosition.LineBottom).X - textView.ScrollOffset.X;
            var endX = visualLine.GetVisualPosition(text.TrimEnd().Length, VisualYPosition.LineBottom).X - textView.ScrollOffset.X;
            var baseline = y + visualLine.Height - 2;
            DrawWave(drawingContext, MarkerColors.Brush(marker.Severity), startX, Math.Max(endX, startX + 8), baseline);
        }
    }

    private static void DrawWave(DrawingContext dc, Brush brush, double x1, double x2, double y)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(x1, y), false, false);
            var up = true;
            for (var x = x1 + 2; x <= x2; x += 2, up = !up)
                ctx.LineTo(new Point(x, up ? y - 2 : y), true, true);
        }
        geometry.Freeze();
        var pen = new Pen(brush, 1);
        pen.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }
}

/// <summary>A narrow gutter left of the line numbers with one dot per marked line.</summary>
public sealed class CodeMarkerMargin : AbstractMargin
{
    private ObservableCollection<CodeMarker>? _markers;

    public CodeMarkerMargin() => Cursor = Cursors.Arrow;

    public ObservableCollection<CodeMarker>? Markers
    {
        get => _markers;
        set
        {
            if (_markers is not null) _markers.CollectionChanged -= OnChanged;
            _markers = value;
            if (_markers is not null) _markers.CollectionChanged += OnChanged;
            InvalidateVisual();
        }
    }

    private void OnChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    protected override Size MeasureOverride(Size availableSize) => new(14, 0);

    protected override void OnTextViewChanged(TextView? oldTextView, TextView? newTextView)
    {
        if (oldTextView is not null) oldTextView.VisualLinesChanged -= OnVisualLinesChanged;
        base.OnTextViewChanged(oldTextView, newTextView);
        if (newTextView is not null) newTextView.VisualLinesChanged += OnVisualLinesChanged;
    }

    private void OnVisualLinesChanged(object? sender, EventArgs e) => InvalidateVisual();

    protected override void OnRender(DrawingContext drawingContext)
    {
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // hit-testable for tooltips
        var view = TextView;
        if (view is null || !view.VisualLinesValid || _markers is not { Count: > 0 }) return;
        foreach (var visualLine in view.VisualLines)
        {
            var marker = MarkerAt(visualLine.FirstDocumentLine.LineNumber);
            if (marker is null || marker.Line != visualLine.FirstDocumentLine.LineNumber) continue;
            var y = visualLine.VisualTop - view.ScrollOffset.Y + visualLine.Height / 2;
            drawingContext.DrawEllipse(MarkerColors.Brush(marker.Severity), null, new Point(7, y), 4, 4);
        }
    }

    public CodeMarker? MarkerAt(int line) =>
        _markers?.Where(m => m.Covers(line)).OrderBy(m => m.Severity).FirstOrDefault();
}

/// <summary>Shows a marker's message when the mouse rests on a marked line (text area or gutter).</summary>
public static class CodeMarkerToolTips
{
    public static void Attach(TextEditor editor, CodeMarkerMargin margin)
    {
        var tip = new ToolTip { Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse, MaxWidth = 460 };

        void Show(int line)
        {
            var marker = margin.MarkerAt(line);
            if (marker is null) return;
            tip.Content = Content(marker);
            tip.IsOpen = true;
        }

        editor.TextArea.TextView.MouseHover += (_, e) =>
        {
            var pos = editor.TextArea.TextView.GetPositionFloor(e.GetPosition(editor.TextArea.TextView) + editor.TextArea.TextView.ScrollOffset);
            if (pos is { } p) Show(p.Line);
        };
        editor.TextArea.TextView.MouseHoverStopped += (_, _) => tip.IsOpen = false;
        margin.MouseMove += (_, e) =>
        {
            var view = editor.TextArea.TextView;
            var y = e.GetPosition(view).Y + view.ScrollOffset.Y;
            var line = view.GetVisualLineFromVisualTop(y)?.FirstDocumentLine.LineNumber;
            if (line is { } l && margin.MarkerAt(l) is not null) { if (!tip.IsOpen) Show(l); }
            else tip.IsOpen = false;
        };
        margin.MouseLeave += (_, _) => tip.IsOpen = false;
    }

    private static object Content(CodeMarker marker)
    {
        var panel = new StackPanel();
        var source = marker.Source switch
        {
            MarkerSource.Compiler => "Compiler",
            MarkerSource.Runtime => "Runtime error",
            MarkerSource.Teacher => "Teacher",
            _ => "HASA Mentor (AI)",
        };
        panel.Children.Add(new TextBlock
        {
            Text = source,
            FontSize = 11,
            Foreground = MarkerColors.Brush(marker.Severity),
            FontWeight = FontWeights.SemiBold,
        });
        panel.Children.Add(new TextBlock { Text = marker.Title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        if (!string.IsNullOrWhiteSpace(marker.Detail))
            panel.Children.Add(new TextBlock { Text = marker.Detail, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        return panel;
    }
}
