using System.Windows;
using System.Windows.Input;

namespace HasaLab.Teacher;

/// <summary>A big Session PIN or enrollment code for the projector.</summary>
public partial class BigCodeWindow : Window
{
    public BigCodeWindow(string title, string code, string subtitle)
    {
        InitializeComponent();
        TitleText.Text = title;
        // "784182" → "784 182": easier to read from far away.
        CodeText.Text = code.Length == 6 && code.All(char.IsAsciiDigit) ? $"{code[..3]} {code[3..]}" : code;
        SubtitleText.Text = subtitle;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
        if (e.Key == Key.F11) ToggleFullScreen();
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e) => ToggleFullScreen();

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void ToggleFullScreen() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
