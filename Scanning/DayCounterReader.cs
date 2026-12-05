using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace RogueToolbox;

/// <summary>
/// The day counter: a row of small cream cells with a digit each, under the right end of the health bar. Only
/// the last three are used; the first stands apart behind an ornament.
/// </summary>
public static class DayCounterReader
{
    private const double UsualBarWidth = 402;   // the inside of the health bar at 1920x1080
    private const int Digits = 3, Wide = 10, Tall = 14;

    /// <summary>The digits as black and white pictures, left to right, or null when the counter isn't there.</summary>
    public static bool[][,]? Read(Picture picture, HealthBar bar)
    {
        var scale = bar.Inside.Width / UsualBarWidth;
        var left = bar.Inside.X + bar.Inside.Width * 7 / 10;
        var right = Math.Min(picture.Width, bar.Inside.X + bar.Inside.Width);
        var top = bar.Inside.Y + bar.Inside.Height;
        var bottom = Math.Min(picture.Height, top + (int)Math.Ceiling(42 * scale));
        var pixels = picture.Bytes;

        (int R, int G, int B) At(int x, int y)
        {
            var i = (y * picture.Width + x) * 4;
            return (pixels[i + 2], pixels[i + 1], pixels[i]);
        }
        bool Cream(int x, int y) => At(x, y) is var (r, g, b) && r >= 215 && g >= 205 && b >= 180 && r - b is >= 5 and <= 65;
        bool Ink(int x, int y) => At(x, y) is var (r, g, b) && r * 3 + g * 6 + b < 1500;

        // The rows of the cells: the tallest run of rows with plenty of cream.
        var rows = Runs(top, bottom, y => Count(left, right, x => Cream(x, y)) >= 15 * scale)
            .OrderByDescending(r => r.To - r.From).FirstOrDefault();
        var height = rows.To - rows.From;
        if (height < 8 * scale) return null;

        var cells = Runs(left, right, x => Count(rows.From, rows.To, y => Cream(x, y)) >= height * 0.35)
            .Where(c => c.To - c.From >= 7 * scale && c.To - c.From <= 18 * scale).ToList();
        if (cells.Count < Digits) return null;
        cells = cells.TakeLast(Digits).ToList();
        if (cells.Zip(cells.Skip(1)).Any(pair => pair.Second.From - pair.First.To > 6 * scale)) return null;

        var digits = cells.Select(cell =>
        {
            // Without the cell's own edges, scaled to one size.
            int x0 = cell.From + 1, width = cell.To - cell.From - 2, y0 = rows.From + 1, tall = height - 2;
            var digit = new bool[Tall, Wide];
            for (var y = 0; y < Tall; y++)
                for (var x = 0; x < Wide; x++)
                    digit[y, x] = Ink(x0 + (int)((x + 0.5) * width / Wide), y0 + (int)((y + 0.5) * tall / Tall));
            return digit;
        }).ToArray();
        // A cell with nothing in it is not a digit.
        return digits.All(d => d.Cast<bool>().Count(ink => ink) >= 5) ? digits : null;
    }

    private static int Count(int from, int to, Func<int, bool> what)
    {
        var count = 0;
        for (var i = from; i < to; i++)
            if (what(i)) count++;
        return count;
    }

    private static IEnumerable<(int From, int To)> Runs(int from, int to, Func<int, bool> inside)
    {
        var start = -1;
        for (var i = from; i <= to; i++)
        {
            if (i < to && inside(i))
            {
                if (start < 0) start = i;
            }
            else if (start >= 0)
            {
                yield return (start, i);
                start = -1;
            }
        }
    }

    /// <summary>
    /// The digits read as a number, or null. They are redrawn large and black on white, twice over: Windows often
    /// reads nothing from three digits alone, and the two halves agreeing shows it was not a guess. Must be called
    /// on the UI thread.
    /// </summary>
    public static async Task<int?> NumberAsync(bool[][,] digits)
    {
        var english = new Language("en-US");
        var engine = (OcrEngine.IsLanguageSupported(english) ? OcrEngine.TryCreateFromLanguage(english) : null)
                     ?? OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine is null) return null;

        // No single size reads every time.
        foreach (var (zoom, round) in new[] { (2, false), (4, false), (5, false), (8, false), (5, true), (8, true) })
        {
            using var bitmap = Draw([.. digits, .. digits], zoom, round);
            var result = await engine.RecognizeAsync(bitmap);
            var text = string.Concat(result.Text.Where(c => !char.IsWhiteSpace(c)))
                .Replace('O', '0').Replace('o', '0').Replace('l', '1').Replace('I', '1').Replace('S', '5');
            if (text.Length == digits.Length * 2 && text.All(char.IsAsciiDigit) && text[..digits.Length] == text[digits.Length..])
                return int.Parse(text[..digits.Length]);
        }
        return null;
    }

    private static SoftwareBitmap Draw(bool[][,] digits, int zoom, bool round)
    {
        const int Margin = 8, Between = 1;
        var width = (Margin * 2 + digits.Length * (Wide + Between)) * zoom;
        var height = (Margin * 2 + Tall) * zoom;
        var corner = round ? zoom * 0.5 : 0;
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            for (var d = 0; d < digits.Length; d++)
                for (var y = 0; y < Tall; y++)
                    for (var x = 0; x < Wide; x++)
                        if (digits[d][y, x])
                            drawing.DrawRoundedRectangle(Brushes.Black, null,
                                new Rect((Margin + d * (Wide + Between) + x) * zoom, (Margin + y) * zoom, zoom, zoom),
                                corner, corner);
        }
        var drawn = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        drawn.Render(visual);
        var pixels = new byte[width * height * 4];
        drawn.CopyPixels(pixels, width * 4, 0);
        return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, width, height,
            BitmapAlphaMode.Premultiplied);
    }
}
