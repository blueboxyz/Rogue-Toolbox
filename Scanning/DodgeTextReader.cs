using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// Looks for the game's white "Dodges:" text and cuts out the number after it. The picture of the label and the
/// method are from the MIT licensed Rogue Lineage Assist Tool.
/// </summary>
public static class DodgeTextReader
{
    /// <summary>The label as the game draws it on a 1920x1080 screen.</summary>
    public static readonly string[] Label =
    [
        "####.###......####....####.###......##.#....#...###...###.....",
        ".#...........#.........#...........##........#...#...#...#....",
        ".#......#...##.....#...#......#...##.........#.......#........",
        ".#......##..#......##..#......##..#..........#.......##.......",
        ".#......##..#......##..#......##..#....#....##........#.....#.",
        ".#.......#..#.......#..#.......#..#.....##...#..#......#....##",
        ".#.......#..#.......#..#.......#..#.....##...#..........#.....",
        ".#.......#..#......##..#.......#..#.....##..##...........#....",
        ".#......#...##.....#...#......#...##....##..##.......#...#....",
        ".#.....##....#....##...#.....##....#....##..##....#.##...#..#.",
        "###..##..........##...###..##..........###..##..###.....#...#.",
    ];

    private const int NumberAfter = 66, NumberWide = 46;   // from the label's left edge

    private static readonly (int X, int Y)[] Ink =
        [.. from y in Enumerable.Range(0, Label.Length) from x in Enumerable.Range(0, Label[0].Length) where Label[y][x] == '#' select (x, y)];

    /// <param name="scale">The game interface's size relative to the 1080p one.</param>
    /// <returns>Present: null when there is too much white to tell. Number: the digits, when present.</returns>
    public static (bool? Present, bool[,]? Number) Read(BitmapSource area, double scale)
    {
        using var picture = Picture.From(area);
        return Read(picture, scale);
    }

    /// <inheritdoc cref="Read(BitmapSource, double)"/>
    public static (bool? Present, bool[,]? Number) Read(Picture area, double scale)
    {
        if (Math.Abs(scale - 1) <= 0.02) return ReadAtUsualSize(area);
        using var resized = Picture.From(new TransformedBitmap(area.ToBitmap(), new ScaleTransform(1 / scale, 1 / scale)));
        return ReadAtUsualSize(resized);
    }

    private static (bool? Present, bool[,]? Number) ReadAtUsualSize(Picture area)
    {
        int width = area.Width, height = area.Height, tall = Label.Length, wide = Label[0].Length;
        if (width < wide || height < tall) return (null, null);

        var white = new bool[height, width];
        var inked = 0;
        var pixels = area.Bytes;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var i = (y * width + x) * 4;
                int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
                int low = Math.Min(r, Math.Min(g, b)), high = Math.Max(r, Math.Max(g, b));
                if (low > 200 && high - low < 40) (white[y, x], inked) = (true, inked + 1);
            }
        if (inked > Ink.Length * 6) return (null, null);

        int best = 0, bestX = 0, bestY = 0;
        for (var top = 0; top <= height - tall; top++)
            for (var left = 0; left <= width - wide; left++)
            {
                var hits = 0;
                foreach (var (x, y) in Ink)
                    if (white[top + y, left + x]) hits++;
                if (hits > best) (best, bestX, bestY) = (hits, left, top);
            }
        if (best < Ink.Length * 0.55) return (false, null);

        int from = Math.Max(0, bestY - 2), to = Math.Min(height, bestY + tall + 2);
        int start = bestX + NumberAfter, end = Math.Min(width, start + NumberWide);
        var number = new bool[to - from, Math.Max(0, end - start)];
        for (var y = from; y < to; y++)
            for (var x = start; x < end; x++)
                number[y - from, x - start] = white[y, x];
        return (true, number);
    }
}
