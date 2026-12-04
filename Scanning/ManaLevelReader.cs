using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// How full the mana bar is. The empty part has a few known colours (from the original tool); anything else,
/// counted up from the bottom, is mana.
/// </summary>
public static class ManaLevelReader
{
    private static readonly (int R, int G, int B)[] Empty =
        [(82, 64, 73), (91, 72, 79), (65, 51, 58), (151, 120, 136), (167, 132, 145), (120, 94, 107)];

    /// <param name="inside">A picture of just the inside of the bar.</param>
    /// <returns>Percent, 0 to 100.</returns>
    public static double Read(BitmapSource inside)
    {
        using var picture = Picture.From(inside);
        return Read(picture);
    }

    public static double Read(Picture picture)
    {
        int width = picture.Width, height = picture.Height;
        var pixels = picture.Bytes;
        // The middle of the bar, away from its rails.
        int from = width * 3 / 10, to = Math.Max(from + 1, width * 7 / 10);

        bool IsEmpty(int y)
        {
            var empty = 0;
            for (var x = from; x < to; x++)
            {
                var i = (y * width + x) * 4;
                int blue = pixels[i], green = pixels[i + 1], red = pixels[i + 2];
                if (Empty.Any(c => Math.Abs(red - c.R) + Math.Abs(green - c.G) + Math.Abs(blue - c.B) <= 18)) empty++;
            }
            return empty * 2 > to - from;
        }

        var bar = new ManaBar(new System.Windows.Int32Rect(0, 0, width, height));
        int bottom = Math.Min(height - 1, bar.YAt(1.5)), top = bar.YAt(100);   // the cap at the very bottom is left out
        var y = bottom;
        while (y >= top && !IsEmpty(y)) y--;
        if (y == bottom) return 0;
        var level = y + 1;
        return Math.Clamp(100.0 * (bottom - level) / Math.Max(1, bottom - top), 0, 100);
    }
}
