using System.Buffers;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// A slot on screen: its number (0-11) and the inside of its square. Measured is false when its own size
/// couldn't be read and the usual one was assumed.
/// </summary>
public record LocatedSlot(int Slot, Int32Rect Rect, bool Measured = true);

/// <summary>Complete is false when a tab was seen whose number could not be read.</summary>
public record Located(IReadOnlyList<LocatedSlot> Slots, bool Complete)
{
    public static readonly Located Nothing = new([], false);
}

/// <summary>
/// Finds however many slots the hotbar shows, wherever it is: parchment squares give the row, and the
/// number tab above each one says which key it is. Colour limits follow the Rogue Lineage Assist Tool.
/// </summary>
public static class SlotLocator
{
    /// <summary>The width of a slot at the interface's usual size; digits and margins are tuned to it.</summary>
    public const int UsualWidth = 54;

    private const int UsualSlack = 7;                 // up to a selected slot's growth
    private const int TabWidth = 16, TabHeight = 12;  // a number tab at the usual size

    public static Located Find(BitmapSource image)
    {
        using var picture = Picture.From(image);
        return Find(picture);
    }

    public static Located Find(Picture picture)
    {
        var (found, slotWidth) = Search(picture);
        // A smaller or larger interface (other screens, display scaling): resize the picture to the usual
        // size, read that, and scale the answer back.
        // A selected slot is a little larger than usual, which alone is no reason to resize.
        if (Math.Abs(slotWidth - UsualWidth) <= UsualSlack || slotWidth is < 30 or > 140) return found;

        // The measured width can be a pixel out, which matters to the small digits: if some are unread,
        // try sizes just either side too, and keep the reading that got the most.
        var factor = (double)UsualWidth / slotWidth;
        var (again, best) = (Located.Nothing, factor);
        var image = picture.ToBitmap();   // only at an unusual interface size
        foreach (var nudge in new[] { 1.0, 1.015, 0.985, 1.03, 0.97 })
        {
            using var resized = Picture.From(new TransformedBitmap(image, new ScaleTransform(factor * nudge, factor * nudge)));
            var (attempt, _) = Search(resized);
            if (attempt.Slots.Count > again.Slots.Count || attempt.Complete && !again.Complete && attempt.Slots.Count == again.Slots.Count)
                (again, best) = (attempt, factor * nudge);
            if (again.Complete) break;
        }
        if (again.Slots.Count == 0 || again.Slots.Count < found.Slots.Count) return found;
        factor = best;

        int Back(int value) => (int)Math.Round(value / factor);
        return again with
        {
            Slots = again.Slots.Select(s => s with
            {
                Rect = new Int32Rect(Back(s.Rect.X), Back(s.Rect.Y),
                    Math.Min(Back(s.Rect.Width), image.PixelWidth - Back(s.Rect.X)),
                    Math.Min(Back(s.Rect.Height), image.PixelHeight - Back(s.Rect.Y))),
            }).ToList(),
        };
    }

    /// <summary>One search at the picture's own size. Also says how wide the squares in it looked.</summary>
    private static (Located Found, int SlotWidth) Search(Picture picture)
    {
        var parchment = ArrayPool<bool>.Shared.Rent(picture.Width * picture.Height);
        try
        {
            return Search(picture.Bytes, parchment, picture.Width, picture.Height);
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(parchment);
        }
    }

    private static (Located Found, int SlotWidth) Search(byte[] pixels, bool[] parchment, int width, int height)
    {
        var seenWidth = 0;
        var perRow = new int[height];
        // On one core: sharing a picture this small between several costs more processor than it saves time.
        ParchmentMask.Fill(pixels, parchment, width, height, perRow);

        var busiest = perRow.Max();
        if (busiest < 20) return (Located.Nothing, 0);

        // Bands of rows with parchment. The right one has number tabs above it. A wide name can thin out the
        // middle rows of a slot (when few others make up for it), so pieces that are only a line of lettering
        // apart belong together.
        List<(int Start, int End)> Bands(double least, int join)
        {
            var bands = new List<(int Start, int End)>();
            foreach (var piece in Runs(height, y => perRow[y] >= least, 3))
            {
                if (bands.Count > 0 && piece.Start - bands[^1].End <= join) bands[^1] = (bands[^1].Start, piece.End);
                else bands.Add(piece);
            }
            return bands.Where(b => b.End - b.Start >= 14).ToList();
        }

        // First the tallest of the busy bands. An open inventory just above the hotbar has far more parchment
        // than a nearly empty one, so then every band with at least a slot's worth, lowest first.
        const int OneSlot = 24;
        var candidates = Bands(busiest / 2.0, 14).OrderByDescending(b => b.End - b.Start)
            .Concat(Bands(OneSlot, 14).OrderByDescending(b => b.End))
            .Concat(Bands(OneSlot, 4).OrderByDescending(b => b.End));

        foreach (var (y0, y1) in candidates)
        {
            var bandHeight = y1 - y0 + 1;
            var perColumn = new int[width];
            for (var y = y0; y <= y1; y++)
            for (int x = 0, i = y * width; x < width; x++, i++)
                if (parchment[i]) perColumn[x]++;
            var squares = Runs(width, x => perColumn[x] >= bandHeight / 2.0, 20);
            if (squares.Count == 0) continue;

            var widths = squares.Select(s => s.End - s.Start + 1).Order().ToList();
            // Of two, take the smaller: the other is probably the selected one.
            var slotWidth = widths[(widths.Count - 1) / 2];
            if (seenWidth == 0) seenWidth = slotWidth;
            squares = squares.Where(s => Math.Abs(s.End - s.Start + 1 - slotWidth) <= Math.Max(3, 0.12 * slotWidth)).ToList();
            var scale = Math.Max(0.5, slotWidth / 54.0);

            var tabs = Tabs(pixels, width, Math.Max(0, y0 - (int)(36 * scale)), Math.Min(height, y0 + (int)(2 * scale)),
                Math.Abs(slotWidth - UsualWidth) <= UsualSlack ? 1 : scale);
            if (tabs.Count == 0) continue;
            var numbers = TabReader.Read(tabs.Select(t => t.Glyph).ToList());

            var found = new List<LocatedSlot>();
            var overSquare = false;
            for (var i = 0; i < tabs.Count; i++)
            {
                if (numbers[i] is not { } slot) continue;
                // A tab is centred on its slot. This also places a slot that has turned white.
                var centre = tabs[i].Centre;
                var square = squares.FirstOrDefault(s => Math.Abs((s.Start + s.End) / 2.0 - centre) <= 0.35 * slotWidth);
                var left = square == default ? (int)Math.Round(centre - slotWidth / 2.0) : square.Start;
                if (left < 0 || left + slotWidth > width) continue;
                var usual = new Int32Rect(left, y0, slotWidth, bandHeight);
                // The selected slot is drawn a little larger, so each one is measured on its own.
                var own = Measure(parchment, width, height, (int)Math.Round(centre), usual);
                found.Add(new LocatedSlot(slot, own ?? usual, own is not null));
                overSquare |= square != default;
            }
            // Only trust tabs that actually sit over at least one parchment square.
            if (found.Count > 0 && overSquare)
                return (new Located(found, numbers.All(n => n is not null)), slotWidth);
        }
        return (Located.Nothing, seenWidth);
    }

    /// <summary>
    /// The extent of the parchment around a slot's centre, which may be larger than the other slots.
    /// Null when it can't be measured (a slot that turned white), so the usual size is used.
    /// </summary>
    private static Int32Rect? Measure(bool[] parchment, int width, int height, int centre, Int32Rect usual)
    {
        // Measure along the margins of the usual square, where there is no lettering.
        const int Inset = 2, Strip = 7;
        bool Mostly(int x0, int y0, int w, int h)
        {
            var count = 0;
            for (var y = y0; y < y0 + h; y++)
            for (var x = x0; x < x0 + w; x++)
                if (parchment[y * width + x]) count++;
            return count * 2 >= w * h;
        }

        bool Column(int x) => Mostly(x, usual.Y + Inset, 1, Strip);
        if (centre < 0 || centre >= width || !Column(centre)) return null;

        int reachX = (int)(usual.Width * 0.75), reachY = (int)(usual.Height * 0.35);
        int left = centre, right = centre;
        while (left > 0 && centre - left < reachX && Column(left - 1)) left--;
        while (right < width - 1 && right - centre < reachX && Column(right + 1)) right++;
        var measuredWidth = right - left + 1;
        if (measuredWidth < usual.Width * 0.9) return null;

        // Grow outwards from the usual top and bottom, which are clear of the lettering.
        bool Row(int y) => Mostly(left, y, measuredWidth, 1);
        int top = usual.Y, bottom = usual.Y + usual.Height - 1;
        while (top > 0 && top > usual.Y - reachY && Row(top - 1)) top--;
        while (bottom < height - 1 && bottom < usual.Y + usual.Height - 1 + reachY && Row(bottom + 1)) bottom++;
        var measuredHeight = bottom - top + 1;
        return new Int32Rect(left, top, measuredWidth, measuredHeight);
    }

    /// <summary>The cream number tabs in a strip: where each is, and the shape of the dark ink in it.</summary>
    private static List<(double Centre, string Glyph)> Tabs(byte[] pixels, int width, int top, int bottom, double scale)
    {
        var strict = TabsMatching(pixels, width, top, bottom, scale, loose: false);
        if (strict.Count >= Profile.SlotCount) return strict;

        // Game lighting shifts the colour, so try a wider band of creams and keep whichever finds more.
        var loose = TabsMatching(pixels, width, top, bottom, scale, loose: true);
        return loose.Count > strict.Count ? loose : strict;
    }

    /// <summary>The cream of a number tab, or with <paramref name="loose"/> a wider band of creams.</summary>
    private static bool IsTab(byte[] pixels, int at, bool loose)
    {
        int b = pixels[at], g = pixels[at + 1], r = pixels[at + 2];
        // Most of the picture is far too dark to be either: that is settled first.
        if (r < 215) return false;
        return loose
            ? g >= 195 && b is >= 140 and <= 215 && r - g is >= 10 and <= 45 && g - b is >= 15 and <= 70
            : Math.Abs(r - 255) + Math.Abs(g - 221) + Math.Abs(b - 162) <= 24;
    }

    private static List<(double, string)> TabsMatching(byte[] pixels, int width, int top, int bottom, double scale, bool loose)
    {
        bool Fill(int x, int y) => IsTab(pixels, (y * width + x) * 4, loose);

        var tabs = new List<(double, string)>();
        var perColumn = new int[width];
        for (var y = top; y < bottom; y++)
        for (int x = 0, at = y * width * 4; x < width; x++, at += 4)
            if (IsTab(pixels, at, loose)) perColumn[x]++;
        foreach (var (x0, x1) in Runs(width, x => perColumn[x] >= 2, Math.Max(8, (int)(10 * scale))))
        {
            var tabWidth = x1 - x0 + 1;
            if (tabWidth > 26 * scale) continue;
            var rows = new List<int>();
            for (var y = top; y < bottom; y++)
            {
                var filled = 0;
                for (var x = x0; x <= x1; x++)
                    if (Fill(x, y)) filled++;
                if (filled >= Math.Max(3, tabWidth / 4)) rows.Add(y);
            }
            if (rows.Count < 8 * scale || rows[^1] - rows[0] + 1 > 18 * scale) continue;
            // A selected slot's tab is drawn larger: shrink it back so its digit has its usual shape.
            var enlarged = scale == 1 && (tabWidth > TabWidth || rows[^1] - rows[0] + 1 > TabHeight);
            var shape = enlarged
                ? Glyph(Shrunk(pixels, width, x0, tabWidth, rows[0], rows[^1] - rows[0] + 1), TabWidth, 0, TabWidth - 1, 0, TabHeight - 1)
                : Glyph(pixels, width, x0, x1, rows[0], rows[^1]);
            if (shape is { } glyph) tabs.Add(((x0 + x1) / 2.0, glyph));
        }
        return tabs;
    }

    /// <summary>A piece of the picture resampled (smoothly) to the size of a usual tab.</summary>
    private static byte[] Shrunk(byte[] pixels, int width, int left, int fromWidth, int top, int fromHeight)
    {
        var small = new byte[TabWidth * TabHeight * 4];
        for (var y = 0; y < TabHeight; y++)
        for (var x = 0; x < TabWidth; x++)
        {
            var sx = Math.Clamp((x + 0.5) * fromWidth / TabWidth - 0.5, 0, fromWidth - 1);
            var sy = Math.Clamp((y + 0.5) * fromHeight / TabHeight - 0.5, 0, fromHeight - 1);
            int x0 = (int)sx, y0 = (int)sy, x1 = Math.Min(x0 + 1, fromWidth - 1), y1 = Math.Min(y0 + 1, fromHeight - 1);
            double fx = sx - x0, fy = sy - y0;
            for (var channel = 0; channel < 4; channel++)
            {
                double At(int px, int py) => pixels[((top + py) * width + left + px) * 4 + channel];
                small[(y * TabWidth + x) * 4 + channel] = (byte)((At(x0, y0) * (1 - fx) + At(x1, y0) * fx) * (1 - fy)
                                                                + (At(x0, y1) * (1 - fx) + At(x1, y1) * fx) * fy);
            }
        }
        return small;
    }

    private static string? Glyph(byte[] pixels, int width, int x0, int x1, int y0, int y1)
    {
        bool Ink(int x, int y)
        {
            var i = (y * width + x) * 4;
            return (pixels[i] + pixels[i + 1] + pixels[i + 2]) / 3 < 150;
        }

        int left = int.MaxValue, right = -1, top = int.MaxValue, bottom = -1;
        for (var y = y0; y <= y1; y++)
        for (var x = x0; x <= x1; x++)
        {
            if (!Ink(x, y)) continue;
            (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
        }
        if (right < 0) return null;

        return string.Join('/', Enumerable.Range(top, bottom - top + 1)
            .Select(y => new string(Enumerable.Range(left, right - left + 1).Select(x => Ink(x, y) ? '#' : '.').ToArray())));
    }

    /// <summary>Stretches of at least <paramref name="minimum"/> consecutive indexes that match.</summary>
    private static List<(int Start, int End)> Runs(int length, Func<int, bool> matches, int minimum)
    {
        var runs = new List<(int, int)>();
        var start = -1;
        for (var i = 0; i <= length; i++)
        {
            if (i < length && matches(i))
            {
                if (start < 0) start = i;
            }
            else if (start >= 0)
            {
                if (i - start >= minimum) runs.Add((start, i - 1));
                start = -1;
            }
        }
        return runs;
    }
}
