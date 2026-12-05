using System.Windows;
using HasaLab.Teacher.Services;
using HasaLab.Teacher.ViewModels;
using Microsoft.Win32;

namespace HasaLab.Teacher;

public partial class App : Application
{
    private ConsoleHost? _host;

    private readonly Queue<DateTime> _recentErrors = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        var theme = new ThemeService();
        theme.Initialize();

        _host = new ConsoleHost(ConsoleSettings.Load());
        var shell = new ShellViewModel(_host, theme, Dispatcher);
        var window = new MainWindow { DataContext = shell };

        shell.ShowBigCode = (title, code, subtitle) => new BigCodeWindow(title, code, subtitle) { Owner = window }.Show();
        shell.PickClassListFile = () =>
        {
            var dialog = new OpenFileDialog
            {
                Title = "Import a class list",
                Filter = "Class list (*.csv;*.txt)|*.csv;*.txt|All files (*.*)|*.*",
            };
            return dialog.ShowDialog(window) == true ? dialog.FileName : null;
        };
        shell.PickFolder = () =>
        {
            var dialog = new OpenFolderDialog { Title = "Choose the folder HASA Student updates are published to" };
            return dialog.ShowDialog(window) == true ? dialog.FolderName : null;
        };
        shell.PickSaveFile = name =>
        {
            var excel = name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase);
            var dialog = new SaveFileDialog
            {
                Title = "Export the results", FileName = name,
                Filter = excel ? "Excel workbook (*.xlsx)|*.xlsx" : "CSV (opens in Excel)|*.csv", DefaultExt = excel ? ".xlsx" : ".csv",
            };
            return dialog.ShowDialog(window) == true ? dialog.FileName : null;
        };
        shell.PickPackageToOpen = () =>
        {
            var dialog = new OpenFileDialog { Title = "Import a problem", Filter = "HASA problem (*.hasa)|*.hasa|All files (*.*)|*.*" };
            return dialog.ShowDialog(window) == true ? dialog.FileName : null;
        };
        shell.PickPackageToSave = name =>
        {
            var dialog = new SaveFileDialog { Title = "Export a problem", FileName = name, Filter = "HASA problem (*.hasa)|*.hasa", DefaultExt = ".hasa" };
            return dialog.ShowDialog(window) == true ? dialog.FileName : null;
        };

        MainWindow = window;
        window.Show();
        _ = shell.StartAsync();
        window.Closed += (_, _) => shell.Shutdown();
    }

    /// <summary>
    /// A UI fault must not take the Hub (and every student's session) down with it: log it, tell the teacher, carry on.
    /// If faults repeat in a burst (e.g. a broken layout re-throwing every frame), let the app close instead of spinning.
    /// </summary>
    private void OnUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        var now = DateTime.UtcNow;
        _recentErrors.Enqueue(now);
        while (_recentErrors.Count > 0 && now - _recentErrors.Peek() > TimeSpan.FromSeconds(10)) _recentErrors.Dequeue();

        string? log = null;
        try
        {
            var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "logs");
            System.IO.Directory.CreateDirectory(folder);
            log = System.IO.Path.Combine(folder, "console-errors.log");
            System.IO.File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // Logging is best effort.
        }

        if (_recentErrors.Count > 5) return;   // not handled: the app closes
        e.Handled = true;
        if (_recentErrors.Count == 1)
            MessageBox.Show(MainWindow!, $"Something went wrong in HASA Console, but HASA Hub is still running.\n\n{e.Exception.Message}" +
                (log is null ? "" : $"\n\nDetails were saved to {log}."), "HASA Console", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Stop the Hub so student PCs see it go away and the ports are released.
        _host?.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(6));
        base.OnExit(e);
    }
}
