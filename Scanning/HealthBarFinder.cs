using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>The inside of the game's health bar, and how much of it is red.</summary>
public record HealthBar(Int32Rect Inside, int Percent);

/// <summary>
/// Finds the health bar above the hotbar by its frame: two long level tan lines, one above the other, in the
/// middle of the game. The red inside them, from the left, is the health.
/// </summary>
public static class HealthBarFinder
{
    private const int ShortestFrame = 150;
    private const double UsualWidth = 410, UsualInset = 4;   // frame width and its end pieces at 1920x1080

    private record Line(int Left, int Right, int Top, int Bottom);

    /// <summary>The part of a game this large to look through: the bottom, centred.</summary>
    public static Int32Rect SearchArea(int gameWidth, int gameHeight)
    {
        var width = Math.Min(gameWidth, Math.Max(800, gameWidth / 2));
        var height = Math.Min(gameHeight, Math.Max(260, gameHeight / 3));
        return new Int32Rect((gameWidth - width) / 2, gameHeight - height, width, height);
    }

    /// <summary>Looks through a picture whose middle column is the middle of the game. Null when there is no bar.</summary>
    public static HealthBar? Find(BitmapSource image)
    {
        using var picture = Picture.From(image);
        return Find(picture);
    }

    public static HealthBar? Find(Picture picture)
    {
        int width = picture.Width, height = picture.Height;
        var pixels = picture.Bytes;
        var centred = Math.Max(8, width / 50);

        (int Red, int Green, int Blue) At(int x, int y)
        {
            var i = (y * width + x) * 4;
            return (pixels[i + 2], pixels[i + 1], pixels[i]);
        }
        bool IsFrame(int x, int y) => At(x, y) is var (r, g, b) && r is >= 180 and <= 235 && g is >= 140 and <= 195 && b is >= 95 and <= 160 && r - g >= 15;
        bool IsFill(int x, int y) => At(x, y) is var (r, g, b) && r >= 90 && g < 80 && b < 80 && r > g * 2;
        bool IsDark(int x, int y) => At(x, y) is var (r, g, b) && r < 150 && g < 150 && b < 150;

        // The long centred frame-coloured stretch of each row, joined with the same stretch on the rows below.
        var lines = new List<Line>();
        for (var y = 0; y < height; y++)
        {
            var start = -1;
            for (var x = 0; x <= width; x++)
            {
                if (x < width && IsFrame(x, y))
                {
                    if (start < 0) start = x;
                    continue;
                }
                if (start >= 0 && x - start >= ShortestFrame && Math.Abs((start + x - 1) / 2 - width / 2) <= centred)
                {
                    if (lines is [.., var last] && y == last.Bottom + 1 && Math.Abs(start - last.Left) <= 3 && Math.Abs(x - 1 - last.Right) <= 3)
                        lines[^1] = last with { Bottom = y };
                    else lines.Add(new Line(start, x - 1, y, y));
                }
                start = -1;
            }
        }

        var frames = from top in lines
                     from bottom in lines
                     where bottom.Top - top.Bottom is >= 10 and <= 60 && Math.Abs(top.Left - bottom.Left) <= 3 && Math.Abs(top.Right - bottom.Right) <= 3
                     orderby top.Right - top.Left descending, bottom.Top - top.Bottom
                     select (top, bottom);
        foreach (var (top, bottom) in frames)
        {
            var inset = Math.Max(2, (int)Math.Round(UsualInset * (top.Right - top.Left + 1) / UsualWidth));
            var left = top.Left + inset;
            var right = top.Right - inset;
            var inner = bottom.Top - top.Bottom - 1;
            int[] rows = [top.Bottom + 1 + inner / 4, top.Bottom + 1 + inner / 2, top.Bottom + 1 + inner * 3 / 4];

            // Filled from the left; a few odd columns (a glint, a number) are stepped over.
            var end = left - 1;
            for (var x = left; x <= right && x - end <= 4; x++)
                if (rows.Count(y => IsFill(x, y)) >= 2) end = x;
            var filled = end - left + 1;
            var total = right - left + 1;

            // An empty bar must still look like one: dark inside, not just any two lines.
            if (filled == 0 && Enumerable.Range(left, total).Count(x => IsDark(x, rows[1])) < total * 0.8) continue;

            var percent = filled >= total - 2 ? 100 : (int)Math.Round(100.0 * filled / total);
            return new HealthBar(new Int32Rect(left, top.Bottom + 1, total, inner), percent);
        }
        return null;
    }
}
