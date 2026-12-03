using System.Collections.Concurrent;
using System.Windows.Media;
using System.Xml;
using HasaLab.Core.Enums;
using HasaLab.Core.Languages;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

namespace HasaLab.Student.Editor;

/// <summary>
/// Syntax highlighting per language and theme. AvalonEdit's built-in definitions are tuned for a white
/// background, so dark mode loads the same <c>.xshd</c> files and lightens every colour (same hue).
/// </summary>
public static class EditorHighlighting
{
    private static readonly ConcurrentDictionary<string, IHighlightingDefinition?> DarkCache = new();

    public static IHighlightingDefinition? For(LanguageInfo language, bool dark)
    {
        // AvalonEdit has no C definition; C++ highlighting covers C.
        var extension = language.Id == LanguageId.C ? ".cpp" : language.FileExtension;
        var light = HighlightingManager.Instance.GetDefinitionByExtension(extension);
        if (!dark || light is null) return light;
        return DarkCache.GetOrAdd(light.Name, _ => LoadDarkVariant(light.Name) ?? light);
    }

    private static IHighlightingDefinition? LoadDarkVariant(string definitionName)
    {
        var assembly = typeof(HighlightingManager).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".xshd", StringComparison.OrdinalIgnoreCase)))
        {
            using var stream = assembly.GetManifestResourceStream(resource);
            if (stream is null) continue;
            using var reader = XmlReader.Create(stream);
            var xshd = HighlightingLoader.LoadXshd(reader);
            if (!string.Equals(xshd.Name, definitionName, StringComparison.Ordinal)) continue;

            foreach (var color in xshd.Elements.OfType<XshdColor>())
            {
                if (color.Foreground?.GetColor(null) is { } fg) color.Foreground = new SimpleHighlightingBrush(Lighten(fg));
                color.Background = null;   // light-mode backgrounds (e.g. PHP tags) glare on dark
            }
            return HighlightingLoader.Load(xshd, HighlightingManager.Instance);
        }
        return null;
    }

    /// <summary>Keeps the hue, raises lightness so the colour reads on a dark background.</summary>
    private static Color Lighten(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, s = 0, h = 0, d = max - min;
        if (d > 0)
        {
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            h /= 6;
        }

        l = Math.Max(l, 0.70);
        s = Math.Min(s, 0.75);

        double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            return t < 1 / 6.0 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2 / 3.0 ? p + (q - p) * (2 / 3.0 - t) * 6 : p;
        }
        double q2 = l < 0.5 ? l * (1 + s) : l + s - l * s, p2 = 2 * l - q2;
        return s == 0
            ? Color.FromRgb((byte)(l * 255), (byte)(l * 255), (byte)(l * 255))
            : Color.FromRgb((byte)(Hue(p2, q2, h + 1 / 3.0) * 255), (byte)(Hue(p2, q2, h) * 255), (byte)(Hue(p2, q2, h - 1 / 3.0) * 255));
    }
}
