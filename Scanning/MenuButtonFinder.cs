using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace RogueToolbox;

/// <summary>Finds the game's "Menu" button, top right, by reading the word on it.</summary>
public static class MenuButtonFinder
{
    private const int ReadWidth = 2400;       // the corner is enlarged to about this, so small text can be read
    private const double MostEnlarged = 4;

    /// <summary>The part of the game area to look in, relative to its top left.</summary>
    public static Int32Rect Corner(int areaWidth, int areaHeight)
    {
        var width = Math.Min(areaWidth, Math.Max(600, areaWidth * 35 / 100));
        var height = Math.Min(areaHeight, Math.Max(220, areaHeight / 5));
        return new Int32Rect(areaWidth - width, 0, width, height);
    }

    /// <summary>
    /// Where the word is within the picture of the corner, or null when it isn't there. Must be called on the UI
    /// thread.
    /// </summary>
    public static async Task<Int32Rect?> FindAsync(BitmapSource corner)
    {
        var english = new Language("en-US");
        var engine = (OcrEngine.IsLanguageSupported(english) ? OcrEngine.TryCreateFromLanguage(english) : null)
                     ?? OcrEngine.TryCreateFromUserProfileLanguages()
                     ?? throw new InvalidOperationException("Windows has no OCR language installed.");

        var wanted = Math.Min(MostEnlarged, ReadWidth / (double)corner.PixelWidth);
        // No single size reads small text every time.
        foreach (var scale in new[] { wanted, wanted * 0.75, wanted * 0.55 })
        {
            using var bitmap = Enlarge(corner, scale);
            var result = await engine.RecognizeAsync(bitmap);
            var word = result.Lines.SelectMany(l => l.Words)
                .FirstOrDefault(w => w.Text.Trim().Equals("Menu", StringComparison.OrdinalIgnoreCase));
            if (word is null) continue;
            var at = word.BoundingRect;
            return new Int32Rect((int)(at.X / scale), (int)(at.Y / scale),
                Math.Max(1, (int)(at.Width / scale)), Math.Max(1, (int)(at.Height / scale)));
        }
        return null;
    }

    private static SoftwareBitmap Enlarge(BitmapSource picture, double scale)
    {
        var scaled = new FormatConvertedBitmap(
            new TransformedBitmap(picture, new ScaleTransform(scale, scale)), PixelFormats.Bgra32, null, 0);
        var pixels = new byte[scaled.PixelWidth * scaled.PixelHeight * 4];
        scaled.CopyPixels(pixels, scaled.PixelWidth * 4, 0);
        // The capture's alpha means nothing, and anything but opaque would blank the text.
        for (var i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
        return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8,
            scaled.PixelWidth, scaled.PixelHeight, BitmapAlphaMode.Premultiplied);
    }
}
