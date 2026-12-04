using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>The inside of the game's mana bar, between its two side rails.</summary>
public record ManaBar(Int32Rect Inside)
{
    // Where 100% and 0% sit, as fractions of the rails' height (from the original tool's mana picture).
    private const double Full = 0.0135, Empty = 0.996;

    public int YAt(double percent) => (int)Math.Round(Inside.Y + Inside.Height * (Full + (Empty - Full) * (1 - percent / 100)));
}

/// <summary>
/// Finds the mana bar by its frame: two long upright orange (or, with a bright interface, cream) rails side
/// by side. Colours and method follow find_mana_bar in the MIT licensed Rogue Lineage Assist Tool.
/// </summary>
public static class ManaBarFinder
{
    private record Rail(int Left, int Right, int Top, int Bottom);

    /// <summary>Looks through a picture of the left part of the game. Null when there is no mana bar in it.</summary>
    public static ManaBar? Find(BitmapSource image, int gameHeight)
    {
        using var picture = Picture.From(image);
        return Find(picture, gameHeight);
    }

    public static ManaBar? Find(Picture picture, int gameHeight)
    {
        int width = picture.Width, height = picture.Height;
        var pixels = picture.Bytes;
        var minimum = Math.Max(60, (int)(gameHeight * 0.12));

        bool IsRail(int x, int y)
        {
            var i = (y * width + x) * 4;
            int blue = pixels[i], green = pixels[i + 1], red = pixels[i + 2];
            if (Math.Abs(red - 230) + Math.Abs(green - 171) + Math.Abs(blue - 113) <= 24) return true;
            return red >= 215 && green >= 205 && blue >= 150 && blue <= red - 28 && Math.Abs(red - green) <= 40;
        }

        // The longest upright stretch of rail colour in each column, merged where neighbouring columns match.
        var rails = new List<Rail>();
        for (var x = 0; x < width; x++)
        {
            int start = -1, bestStart = 0, bestLength = 0;
            for (var y = 0; y <= height; y++)
            {
                if (y < height && IsRail(x, y))
                {
                    if (start < 0) start = y;
                }
                else if (start >= 0)
                {
                    if (y - start > bestLength) (bestStart, bestLength) = (start, y - start);
                    start = -1;
                }
            }
            if (bestLength < minimum) continue;

            var bottom = bestStart + bestLength - 1;
            if (rails is [.., var last] && x == last.Right + 1 && Math.Abs(bestStart - last.Top) <= 2 && Math.Abs(bottom - last.Bottom) <= 2)
                rails[^1] = new Rail(last.Left, x, Math.Min(bestStart, last.Top), Math.Max(bottom, last.Bottom));
            else
                rails.Add(new Rail(x, x, bestStart, bottom));
        }

        // The tallest pair that start and end together, a bar's width apart.
        var best = (from a in rails
                    from b in rails
                    where b.Left - a.Left is >= 10 and <= 300 && Math.Abs(a.Top - b.Top) <= 3 && Math.Abs(a.Bottom - b.Bottom) <= 3
                    orderby a.Bottom - a.Top descending
                    select new { a, b }).FirstOrDefault();
        if (best is null) return null;

        var left = best.a.Right + 1;
        var inside = best.b.Left - left;
        return inside < 4 ? null : new ManaBar(new Int32Rect(left, best.a.Top, inside, best.a.Bottom - best.a.Top + 1));
    }
}
