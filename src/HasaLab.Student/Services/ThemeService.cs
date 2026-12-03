using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace HasaLab.Student.Services;

public enum AppTheme { Light, Dark }

/// <summary>
/// Swaps <c>Themes/Light.xaml</c> / <c>Themes/Dark.xaml</c> at runtime. Every themed brush is used via
/// <c>DynamicResource</c>, so the whole UI updates in place. The first launch follows the Windows app
/// theme; after that the student's choice is remembered for their Windows account.
/// </summary>
public sealed class ThemeService
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HasaLab", "student-ui.json");

    private sealed record UiSettings(AppTheme Theme);

    public AppTheme Current { get; private set; } = AppTheme.Light;
    public bool IsDark => Current == AppTheme.Dark;

    public event Action<AppTheme>? ThemeChanged;

    /// <summary>Applies the saved theme, or the Windows app theme when nothing is saved yet.</summary>
    public void Initialize() => Apply(LoadSaved() ?? SystemTheme(), save: false);

    public void Toggle() => Apply(IsDark ? AppTheme.Light : AppTheme.Dark);

    public void Apply(AppTheme theme, bool save = true)
    {
        var merged = Application.Current.Resources.MergedDictionaries;
        var fresh = new ResourceDictionary { Source = new Uri($"Themes/{theme}.xaml", UriKind.Relative) };
        var existing = merged.FirstOrDefault(d => d.Source?.OriginalString.StartsWith("Themes/", StringComparison.Ordinal) == true);
        if (existing is null) merged.Insert(0, fresh);
        else merged[merged.IndexOf(existing)] = fresh;

        Current = theme;
        if (save) Save(theme);
        ThemeChanged?.Invoke(theme);
    }

    private static AppTheme SystemTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light == 0 ? AppTheme.Dark : AppTheme.Light;
    }

    private static AppTheme? LoadSaved()
    {
        try
        {
            return File.Exists(SettingsPath)
                ? JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(SettingsPath))?.Theme
                : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void Save(AppTheme theme)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new UiSettings(theme)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A read-only profile on a lab PC just means the choice isn't remembered.
        }
    }
}
