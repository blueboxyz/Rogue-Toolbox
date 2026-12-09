using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace RogueToolbox;

/// <summary>Reads the number beside the silver coin in the game's bottom left corner. Must be called on the UI thread.</summary>
public static class SilverReader
{
    private const int FromX = 26, Half = 9, Zoom = 5, Margin = 10;

    /// <returns>The silver held, or null when the counter isn't on screen or could not be read.</returns>
    public static async Task<long?> ReadAsync(Picture picture)
    {
        if (SilverCounterFinder.Find(picture) is not { } end) return null;
        var left = FromX;
        var right = Math.Min(picture.Width, (int)end.X + 3);
        var top = Math.Max(0, (int)end.Y - Half);
        var height = Math.Min(picture.Height - top, 2 * Half + 1);
        var width = right - left;
        if (width < 8 || height < 8) return null;

        var english = new Language("en-US");
        var engine = (OcrEngine.IsLanguageSupported(english) ? OcrEngine.TryCreateFromLanguage(english) : null)
                     ?? OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine is null) return null;

        // White digits become black ones on white, and are drawn large.
        var pixels = picture.Bytes;
        var visual = new DrawingVisual();
        var drawnWidth = (width + 2 * Margin) * Zoom;
        var drawnHeight = (height + 2 * Margin) * Zoom;
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.White, null, new Rect(0, 0, drawnWidth, drawnHeight));
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var i = ((top + y) * picture.Width + left + x) * 4;
                    if (Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2])) >= 190)
                        drawing.DrawRectangle(Brushes.Black, null, new Rect((Margin + x) * Zoom, (Margin + y) * Zoom, Zoom, Zoom));
                }
        }
        var drawn = new RenderTargetBitmap(drawnWidth, drawnHeight, 96, 96, PixelFormats.Pbgra32);
        drawn.Render(visual);
        var bytes = new byte[drawnWidth * drawnHeight * 4];
        drawn.CopyPixels(bytes, drawnWidth * 4, 0);
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(), BitmapPixelFormat.Bgra8, drawnWidth, drawnHeight,
            BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(bitmap);
        var digits = new string(result.Text.Replace('O', '0').Replace('o', '0').Replace('l', '1').Replace('I', '1')
            .Where(char.IsAsciiDigit).ToArray());
        return digits.Length is > 0 and <= 12 && long.TryParse(digits, out var silver) ? silver : null;
    }
}
