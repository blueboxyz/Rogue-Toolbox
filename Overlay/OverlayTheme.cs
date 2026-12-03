using System.IO;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>The overlay's Rogue Lineage style: every colour and the font are here.</summary>
internal static class OverlayTheme
{
    public static readonly Brush Parchment = Solid(0xF0, 0xE3, 0xDA, 0xC8);
    public static readonly Brush Brown = Solid(0xFF, 0x6D, 0x57, 0x36);
    public static readonly Brush Ink = Solid(0xFF, 0x3B, 0x2F, 0x20);
    public static readonly Brush Cream = Solid(0xFF, 0xFB, 0xF1, 0xD5);
    public static readonly Brush Shadow = Solid(0xDD, 0x1C, 0x14, 0x0A);
    public static readonly Brush Gold = Solid(0xFF, 0xE0, 0xC5, 0x7E);

    // Uses Cinzel when Fonts\Cinzel*.ttf ships next to the program, otherwise Cambria.
    public static readonly Typeface Font = new(
        new FontFamily(new Uri(Path.Combine(AppContext.BaseDirectory, " ").TrimEnd()), "./Fonts/#Cinzel, Cambria"),
        System.Windows.FontStyles.Normal, System.Windows.FontWeights.Bold, System.Windows.FontStretches.Normal);

    public static Brush Solid(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    public static Brush Solid(Color color) => Solid(color.A, color.R, color.G, color.B);
}
