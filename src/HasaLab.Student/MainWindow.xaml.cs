using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using HasaLab.Student.Editor;
using HasaLab.Student.Services;
using HasaLab.Student.ViewModels;

namespace HasaLab.Student;

public partial class MainWindow : Window
{
    private readonly CodeMarkerRenderer _markerRenderer;
    private readonly CodeMarkerMargin _markerMargin = new();
    private readonly BlankRenderer _blankRenderer;
    private readonly ICSharpCode.AvalonEdit.Editing.IReadOnlySectionProvider _noReadOnlySections;
    private ShellViewModel? _shell;
    private WorkspaceViewModel? _workspace;

    public MainWindow(ThemeService theme)
    {
        InitializeComponent();

        // Error/Mentor markers: a dot gutter left of the line numbers, tinted lines with wavy underlines, hover tooltips.
        _markerRenderer = new CodeMarkerRenderer(Editor.TextArea.TextView);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_markerRenderer);
        Editor.TextArea.LeftMargins.Insert(0, _markerMargin);
        CodeMarkerToolTips.Attach(Editor, _markerMargin);

        // My Work (FR-S-19): the returned code shows the teacher's and HASA Mentor's comments the same way.
        var myWorkRenderer = new CodeMarkerRenderer(MyWorkCode.TextArea.TextView);
        MyWorkCode.TextArea.TextView.BackgroundRenderers.Add(myWorkRenderer);
        var myWorkMargin = new CodeMarkerMargin();
        MyWorkCode.TextArea.LeftMargins.Insert(0, myWorkMargin);
        CodeMarkerToolTips.Attach(MyWorkCode, myWorkMargin);

        // Fill-in-the-blank problems (§6.2): locked template, highlighted blanks, Tab between blanks.
        _noReadOnlySections = Editor.TextArea.ReadOnlySectionProvider;
        _blankRenderer = new BlankRenderer(Editor.TextArea.TextView);
        Editor.TextArea.TextView.BackgroundRenderers.Add(_blankRenderer);
        Editor.TextArea.PreviewKeyDown += OnEditorPreviewKeyDown;

        // §8.2: in a session that turns off external paste, only text copied inside HASA Student can be pasted.
        PasteGuard.Register();
        DataObject.AddPastingHandler(Editor.TextArea, OnEditorPasting);
        Editor.TextArea.PreviewDrop += OnEditorPreviewDrop;
        Editor.TextArea.Caret.PositionChanged += (_, _) => _workspace?.CaretMoved(Editor.TextArea.Caret.Offset);

        theme.ThemeChanged += _ => ApplyEditorTheme();
        ApplyEditorTheme();
        DataContextChanged += (_, e) =>
        {
            if (_shell is not null) _shell.PropertyChanged -= OnShellPropertyChanged;
            _shell = e.NewValue as ShellViewModel;
            if (_shell is not null) _shell.PropertyChanged += OnShellPropertyChanged;
            if (_shell?.Lockdown is { } lockdown)
                lockdown.PropertyChanged += (_, p) => { if (p.PropertyName == nameof(LockdownViewModel.IsKiosk)) ApplyKiosk(lockdown.IsKiosk); };
            AttachWorkspace(_shell?.Workspace);
            myWorkRenderer.Markers = _shell?.MyWork.Markers;
            myWorkMargin.Markers = _shell?.MyWork.Markers;
        };
        StateChanged += (_, _) =>
        {
            if (_beforeKiosk is not null && WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            OnWindowStateChanged();
        };
        // §9.1 layer 1: in a lockdown the window takes itself back if anything else gets focus, and can't be closed.
        Deactivated += (_, _) =>
        {
            if (_beforeKiosk is not null) Dispatcher.BeginInvoke(() => Activate(), System.Windows.Threading.DispatcherPriority.Background);
        };
        Closing += (_, e) => { if (_beforeKiosk is not null) e.Cancel = true; };
        Closed += (_, _) => _keyboardHook.Dispose();

        // §10.2 hold-to-reveal: a quick click or a glance can't uncover the code, a deliberate 1-second hold can.
        _holdTimer.Tick += (_, _) =>
        {
            CancelHold();
            _shell?.RevealTemporaryCommand.Execute(null);
        };
        HoldToReveal.MouseLeftButtonDown += (_, e) => { StartHold(); HoldToReveal.CaptureMouse(); e.Handled = true; };
        HoldToReveal.MouseLeftButtonUp += (_, _) => { HoldToReveal.ReleaseMouseCapture(); CancelHold(); };
        HoldToReveal.LostMouseCapture += (_, _) => CancelHold();
        HoldToReveal.KeyDown += (_, e) => { if (e.Key is Key.Space or Key.Enter && !e.IsRepeat) StartHold(); };
        HoldToReveal.KeyUp += (_, e) => { if (e.Key is Key.Space or Key.Enter) CancelHold(); };
    }

    private readonly System.Windows.Threading.DispatcherTimer _holdTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private void StartHold()
    {
        _holdTimer.Stop();
        _holdTimer.Start();
        HoldProgress.BeginAnimation(WidthProperty, new System.Windows.Media.Animation.DoubleAnimation(0, HoldToReveal.ActualWidth, TimeSpan.FromSeconds(1)));
    }

    private void CancelHold()
    {
        _holdTimer.Stop();
        HoldProgress.BeginAnimation(WidthProperty, null);
        HoldProgress.Width = 0;
    }

    // ── Kiosk window (§9.1 layers 1 and 2) ─────────────────────────────────────────

    private readonly Lockdown.KeyboardHook _keyboardHook = new();
    private readonly List<Window> _covers = [];
    private (double Left, double Top, double Width, double Height, WindowState State)? _beforeKiosk;

    /// <summary>
    /// Locked down: the window covers its whole monitor (taskbar included) above everything, the other monitors are
    /// blacked out, and the keyboard hook blocks Alt+Tab, the Windows key and the rest of <see cref="Lockdown.KeyFilter"/>.
    /// Released: all of it is undone and the window goes back where it was.
    /// </summary>
    private void ApplyKiosk(bool on)
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (on)
        {
            if (_beforeKiosk is not null) return;
            _beforeKiosk = (Left, Top, Width, Height, WindowState);
            WindowState = WindowState.Normal;
            var mine = Lockdown.Monitors.Of(handle);
            Topmost = true;
            Lockdown.Monitors.Place(handle, mine, topmost: true);
            foreach (var monitor in Lockdown.Monitors.All().Where(m => m != mine)) _covers.Add(CoverWindow(monitor));
            _keyboardHook.Install();
            Activate();
            return;
        }
        if (_beforeKiosk is not { } before) return;
        _keyboardHook.Uninstall();
        foreach (var cover in _covers) cover.Close();
        _covers.Clear();
        _beforeKiosk = null;
        Topmost = false;
        Lockdown.Monitors.SetTopmost(handle, false);
        (Left, Top, Width, Height) = (before.Left, before.Top, before.Width, before.Height);
        WindowState = before.State;
    }

    private static Window CoverWindow(Lockdown.Monitors.Rect monitor)
    {
        var cover = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            Background = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A)),
            Content = new System.Windows.Controls.TextBlock
            {
                Text = "HASA Lab session in progress",
                Foreground = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)),
                FontSize = 22,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        cover.SourceInitialized += (_, _) => Lockdown.Monitors.Place(new System.Windows.Interop.WindowInteropHelper(cover).Handle, monitor, topmost: true);
        cover.Show();
        return cover;
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.Workspace)) AttachWorkspace(_shell?.Workspace);
    }

    private void AttachWorkspace(WorkspaceViewModel? workspace)
    {
        if (_workspace is not null)
        {
            _workspace.GoToLineRequested -= GoToLine;
            _workspace.PropertyChanged -= OnWorkspacePropertyChanged;
        }
        _workspace = workspace;
        if (_workspace is not null)
        {
            _workspace.GoToLineRequested += GoToLine;
            _workspace.PropertyChanged += OnWorkspacePropertyChanged;
        }
        _markerRenderer.Markers = _workspace?.Markers;
        _markerMargin.Markers = _workspace?.Markers;
        ApplyBlanks();
    }

    private void OnWorkspacePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The blanks follow the document: re-applied when the Privacy Shield gives the code back.
        if (e.PropertyName is nameof(WorkspaceViewModel.Blanks) or nameof(WorkspaceViewModel.IsCodeHidden)) ApplyBlanks();
    }

    /// <summary>
    /// Locks everything but the blanks. Runs after the editor has switched to the blanks' document (the view model sets
    /// Document, then Blanks); the caret starts in the first blank.
    /// </summary>
    private void ApplyBlanks() => ApplyBlanks(retries: 3);

    private void ApplyBlanks(int retries)
    {
        var blanks = _workspace?.IsCodeHidden == true ? null : _workspace?.Blanks;   // nothing to fill while the shield is up
        if (blanks is not null && Editor.Document != blanks.Document)
        {
            // The Document binding hasn't caught up yet (a new workspace): try again once it has. Never set
            // Editor.Document here, that would replace the binding.
            Editor.TextArea.ReadOnlySectionProvider = _noReadOnlySections;
            _blankRenderer.Regions = null;
            if (retries > 0) Dispatcher.BeginInvoke(() => ApplyBlanks(retries - 1), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }
        Editor.TextArea.ReadOnlySectionProvider = blanks is null ? _noReadOnlySections : blanks;
        _blankRenderer.Regions = blanks;
        if (blanks is { Blanks.Count: > 0 })
        {
            var first = blanks.Blanks[0];
            Editor.TextArea.Caret.Offset = first.EndOffset;
            _workspace?.CaretMoved(first.EndOffset);
        }
    }

    private void OnEditorPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (_workspace is not { BlockExternalPaste: true } workspace) return;
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text || PasteGuard.IsInternal(text)) return;
        e.CancelCommand();
        BlockedExternalText(workspace, text, "Pasted");
    }

    /// <summary>Text dragged in from another app counts as an external paste; moving text inside the editor doesn't.</summary>
    private void OnEditorPreviewDrop(object sender, DragEventArgs e)
    {
        if (_workspace is not { BlockExternalPaste: true } workspace) return;
        if (e.Data.GetData(DataFormats.UnicodeText) is not string text || PasteGuard.IsInternal(text)) return;
        if (!Editor.TextArea.Selection.IsEmpty && Editor.TextArea.Selection.GetText() == text) return;   // moving the student's own selection
        e.Effects = DragDropEffects.None;
        e.Handled = true;
        BlockedExternalText(workspace, text, "Dropped");
    }

    private void BlockedExternalText(WorkspaceViewModel workspace, string text, string how)
    {
        workspace.SaveStatus = "Pasting text from outside HASA Student is turned off for this activity.";
        _ = _shell?.Account.ReportViolationAsync(HasaLab.Core.Enums.ViolationType.ExternalPaste,
            $"{how} {text.Length} characters copied outside HASA Student into {workspace.Problem.Title}.");
    }

    /// <summary>Tab / Shift+Tab jump between blanks and select the answer, so typing replaces it.</summary>
    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || _workspace?.Blanks is not { } blanks || (Keyboard.Modifiers & ModifierKeys.Control) != 0) return;
        var target = blanks.Next(Editor.TextArea.Caret.Offset, backwards: (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
        if (target is null) return;
        e.Handled = true;
        Editor.Select(target.StartOffset, target.Length);
        Editor.TextArea.Caret.Offset = target.EndOffset;
        Editor.TextArea.Caret.BringCaretToView();
    }

    /// <summary>Clicking a line number (compile error or Mentor finding) puts the caret on that line (§4.1).</summary>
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
    /// <summary>A list inside a scrolling list passes the mouse wheel up, so the outer list scrolls.</summary>
    private void ForwardMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not UIElement element) return;
        e.Handled = true;
        var parent = VisualTreeHelper.GetParent(element) as UIElement;
        parent?.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = sender });
    }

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
        _blankRenderer.Fill = (Brush)FindResource("EditorBlank");
        _blankRenderer.Border = new Pen((Brush)FindResource("EditorBlankBorder"), 1);
        textView.InvalidateLayer(_blankRenderer.Layer);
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
        MaximizeButton.Content = maximized ? "" : "";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
    }
}
