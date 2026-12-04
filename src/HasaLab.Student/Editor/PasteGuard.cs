using System.Windows;

namespace HasaLab.Student.Editor;

/// <summary>
/// §8.2 paste policy: when an activity turns off external paste, only text copied (or cut) inside HASA Student can be
/// pasted into the code editor. Every copy in the app is remembered (the last few texts), so a student can still move
/// their own code around and copy a sample input from the statement.
/// </summary>
public static class PasteGuard
{
    private const int Remembered = 20;
    private static readonly LinkedList<string> Copied = new();
    private static bool _registered;

    /// <summary>Watches copies in every HASA Student control (call once at startup, on the UI thread).</summary>
    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(typeof(UIElement), DataObject.CopyingEvent, new DataObjectCopyingEventHandler((_, e) =>
        {
            if (e.DataObject.GetData(DataFormats.UnicodeText) is string text) Remember(text);
        }));
    }

    public static void Remember(string text)
    {
        text = Normalize(text);
        if (text.Length == 0) return;
        Copied.Remove(text);
        Copied.AddFirst(text);
        while (Copied.Count > Remembered) Copied.RemoveLast();
    }

    /// <summary>True when the text was copied inside HASA Student (line endings and trailing spaces don't matter).</summary>
    public static bool IsInternal(string text)
    {
        var normalized = Normalize(text);
        return normalized.Length == 0 || Copied.Contains(normalized);
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n").Trim();
}
