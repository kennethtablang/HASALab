using System.Runtime.ExceptionServices;
using HasaLab.Student.Editor;
using ICSharpCode.AvalonEdit.Editing;

namespace HasaLab.Hub.Tests;

/// <summary>
/// HASA Student's fill-in-the-blank editor (§6.2), driven through a real AvalonEdit text area the way typing, deleting
/// and pasting do: only the blanks can change.
/// </summary>
public class BlankEditorTests
{
    private const string Template = "x = {{blank:1}};\nprint({{blank:2}})\n";

    /// <summary>WPF controls need an STA thread.</summary>
    private static void OnSta(Action action)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        error?.Throw();
    }

    private static TextArea AreaFor(BlankRegions regions) => new() { Document = regions.Document, ReadOnlySectionProvider = regions };

    [Fact]
    public void Typing_only_changes_the_blanks() => OnSta(() =>
    {
        var regions = BlankRegions.Create(Template, null);
        var area = AreaFor(regions);
        Assert.Equal("x = ;\nprint()\n", regions.Document.Text);
        Assert.True(regions.AllEmpty);

        area.Caret.Offset = regions.Blanks[0].StartOffset;
        area.PerformTextInput("4");
        area.PerformTextInput("2");
        area.Caret.Offset = regions.Blanks[1].StartOffset;
        area.PerformTextInput("x * 2");
        Assert.Equal("x = 42;\nprint(x * 2)\n", regions.Document.Text);
        Assert.Equal(new Dictionary<int, string> { [1] = "42", [2] = "x * 2" }, regions.Answers());

        // The locked code can't be typed into…
        area.Caret.Offset = 1;
        area.PerformTextInput("zz");
        Assert.Equal("x = 42;\nprint(x * 2)\n", regions.Document.Text);

        // …or deleted: a select-all delete clears just the answers, and the emptied blanks still take typing.
        area.Selection = Selection.Create(area, 0, regions.Document.TextLength);
        area.Selection.ReplaceSelectionWithText("");
        Assert.Equal("x = ;\nprint()\n", regions.Document.Text);
        area.Caret.Offset = regions.Blanks[0].StartOffset;
        area.PerformTextInput("7");
        Assert.Equal("x = 7;\nprint()\n", regions.Document.Text);
    });

    [Fact]
    public void Saved_answers_are_restored_and_tab_moves_between_blanks() => OnSta(() =>
    {
        var regions = BlankRegions.Create(Template, new Dictionary<int, string> { [1] = "1", [2] = "x" }, new Dictionary<int, string> { [2] = "Print x." });
        Assert.Equal("x = 1;\nprint(x)\n", regions.Document.Text);
        Assert.Equal("Print x.", regions.Blanks[1].Hint);

        var first = regions.Blanks[0];
        var second = regions.Blanks[1];
        Assert.Same(second, regions.Next(first.StartOffset, backwards: false));
        Assert.Same(first, regions.Next(second.EndOffset, backwards: false));     // wraps around
        Assert.Same(first, regions.Next(second.StartOffset, backwards: true));
        Assert.Same(first, regions.Next(0, backwards: false));                    // from locked code: the next blank
        Assert.Same(second, regions.At(second.EndOffset));
        Assert.Null(regions.At(0));
    });
}
