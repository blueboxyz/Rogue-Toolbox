using System.Windows;

namespace RogueToolbox;

/// <summary>
/// How many are stacked on a slot or inventory card, from the small cream "x2" tab at its bottom edge. The digits
/// are the ones on the number tabs above the hotbar, so they are told apart the same way.
/// </summary>
public static class StackCountReader
{
    /// <returns>The number on the tab; 1 when there is no tab; null when there is one that can't be read.</returns>
    public static int? Read(Picture picture, Int32Rect slot)
    {
        var glyphs = Glyphs(picture, slot);
        if (glyphs is null) return 1;
        if (glyphs.Count is < 2 or > 4) return null;   // an "x" and one to three digits
        var count = 0;
        foreach (var glyph in glyphs.Skip(1))
        {
            if (TabReader.Digit(glyph) is not { } digit) return null;
            count = count * 10 + digit;
        }
        return count > 1 ? count : null;
    }

    /// <summary>The shapes written on the tab, left to right, or null when there is no tab.</summary>
    public static List<string>? Glyphs(Picture picture, Int32Rect slot)
    {
        var pixels = picture.Bytes;
        var scale = slot.Width / (double)SlotLocator.UsualWidth;
        var middle = slot.X + slot.Width / 2;
        int left = Math.Max(0, middle - (int)(18 * scale)), right = Math.Min(picture.Width, middle + (int)(18 * scale));
        int top = Math.Max(0, slot.Y + slot.Height - (int)(8 * scale));
        var bottom = Math.Min(picture.Height, slot.Y + slot.Height + (int)(16 * scale));

        // The tab's cream is yellower than a slot's parchment, which has far more blue in it.
        bool Cream(int x, int y)
        {
            var i = (y * picture.Width + x) * 4;
            int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
            return r >= 215 && g >= 190 && b is >= 120 and <= 205 && r - b >= 50;
        }
        bool Ink(int x, int y)
        {
            var i = (y * picture.Width + x) * 4;
            return (pixels[i] + pixels[i + 1] + pixels[i + 2]) / 3 < 150;
        }

        var rows = Enumerable.Range(top, Math.Max(0, bottom - top))
            .Where(y => Enumerable.Range(left, Math.Max(0, right - left)).Count(x => Cream(x, y)) >= 8 * scale).ToList();
        if (rows.Count < 7 * scale) return null;
        int y0 = rows[0], y1 = rows[^1];
        var columns = Enumerable.Range(left, right - left)
            .Where(x => Enumerable.Range(y0, y1 - y0 + 1).Count(y => Cream(x, y)) >= (y1 - y0 + 1) * 0.4).ToList();
        if (columns.Count < 8 * scale) return null;
        int x0 = columns[0], x1 = columns[^1];

        // Ink inside the tab only: its own dark edge is left out.
        bool Written(int x) => Enumerable.Range(y0 + 1, Math.Max(0, y1 - y0 - 1)).Any(y => Ink(x, y));
        var glyphs = new List<string>();
        for (var x = x0 + 1; x < x1; x++)
        {
            if (!Written(x)) continue;
            var end = x;
            while (end + 1 < x1 && Written(end + 1)) end++;
            // Two shapes run together by a faint pixel are cut where the least ink is.
            var widest = (int)Math.Ceiling(7 * scale);
            if (end - x + 1 > widest)
                end = Enumerable.Range(x + (int)(4 * scale), Math.Max(1, Math.Min(end - x - (int)(4 * scale), widest)))
                    .MinBy(column => Enumerable.Range(y0 + 1, y1 - y0 - 1).Count(y => Ink(column, y)));
            var inked = Enumerable.Range(y0 + 1, y1 - y0 - 1)
                .Where(y => Enumerable.Range(x, end - x + 1).Any(column => Ink(column, y))).ToList();
            glyphs.Add(string.Join('/', Enumerable.Range(inked[0], inked[^1] - inked[0] + 1)
                .Select(y => new string(Enumerable.Range(x, end - x + 1).Select(column => Ink(column, y) ? '#' : '.').ToArray()))));
            x = end;
        }
        return glyphs;
    }
}
