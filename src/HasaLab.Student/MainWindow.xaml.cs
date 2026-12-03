using System.Windows;
using System.Windows.Media;
using HasaLab.Student.Services;
using HasaLab.Student.ViewModels;

namespace HasaLab.Student;

public partial class MainWindow : Window
{
    public MainWindow(ThemeService theme)
    {
        InitializeComponent();
        theme.ThemeChanged += _ => ApplyEditorTheme();
        ApplyEditorTheme();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is WorkspaceViewModel old) old.GoToLineRequested -= GoToLine;
            if (e.NewValue is WorkspaceViewModel vm) vm.GoToLineRequested += GoToLine;
        };
        StateChanged += (_, _) => OnWindowStateChanged();
    }

    /// <summary>Clicking a compile error's line number puts the caret on that line (§4.1).</summary>
    private void GoToLine(int line)
    {
        if (line < 1 || line > Editor.Document.LineCount) return;
        var target = Editor.Document.GetLineByNumber(line);
        Editor.Focus();
        Editor.TextArea.Caret.Offset = target.Offset;
        Editor.Select(target.Offset, target.Length);
        Editor.ScrollTo(line, 1);
    }

    /// <summary>Editor brushes that AvalonEdit exposes only as plain properties (no DynamicResource).</summary>
    private void ApplyEditorTheme()
    {
        var textView = Editor.TextArea.TextView;
        textView.CurrentLineBackground = (Brush)FindResource("EditorCurrentLine");
        textView.CurrentLineBorder = new Pen(Brushes.Transparent, 0);
        var selection = ((SolidColorBrush)FindResource("EditorSelection")).Color;
        Editor.TextArea.SelectionBrush = new SolidColorBrush(selection);
        Editor.TextArea.SelectionBorder = null;
        Editor.TextArea.SelectionForeground = null;
        Editor.TextArea.Caret.CaretBrush = (Brush)FindResource("EditorForeground");
    }

    // ── Custom title bar (WindowChrome) ─────────────────────────────────────────
    private void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private void OnWindowStateChanged()
    {
        var maximized = WindowState == WindowState.Maximized;
        // A maximized chrome-less window extends past the screen by the resize border; pad it back in.
        RootGrid.Margin = maximized ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
    }
}
