using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace RogueToolbox;

public static class HotbarScanner
{
    // The enlargement changes what OCR makes of small text, and no single size reads every slot reliably.
    private static readonly int[] Scales = [5, 3, 7, 4, 6];
    private const int Padding = 20;

    /// <summary>The 12 slot rectangles in pixels, relative to the top left of the game area.</summary>
    public static Int32Rect[] SlotRects(BarLayout bar, int areaWidth, int areaHeight)
    {
        var left = areaWidth / 2.0 - BarLayout.DefaultLeftOfCentre + bar.OffsetX;
        var top = areaHeight - BarLayout.DefaultAboveBottom + bar.OffsetY;
        return Enumerable.Range(0, Profile.SlotCount)
            .Select(i => new Int32Rect((int)Math.Round(left + i * bar.Pitch), top, bar.Width, bar.Height))
            .ToArray();
    }

    /// <summary>
    /// Reads the text in each slot, retrying at other sizes until <paramref name="recognised"/> accepts it.
    /// Must be called on the UI thread.
    /// </summary>
    public static async Task<string[]> ReadAsync(BitmapSource image, Int32Rect[] slots, Func<string, bool> recognised)
    {
        OcrEngine engine;
        using (InputDelayLog.Doing("getting text reading ready"))
        {
            var english = new Language("en-US");
            engine = (OcrEngine.IsLanguageSupported(english) ? OcrEngine.TryCreateFromLanguage(english) : null)
                     ?? OcrEngine.TryCreateFromUserProfileLanguages()
                     ?? throw new InvalidOperationException("Windows has no OCR language installed.");
        }

        var texts = new string[slots.Length];
        for (var i = 0; i < slots.Length; i++)
        {
            var r = slots[i];
            if (r.X < 0 || r.Y < 0 || r.Width <= 0 || r.Height <= 0 ||
                r.X + r.Width > image.PixelWidth || r.Y + r.Height > image.PixelHeight)
                throw new InvalidOperationException("The slot boxes are outside the screen. Check the box position settings.");

            var slot = new CroppedBitmap(image, r);
            texts[i] = "";
            foreach (var scale in Scales)
            {
                // Enlarge to the same final size whatever size the game draws its slots.
                SoftwareBitmap enlarged;
                using (InputDelayLog.Doing("enlarging text to read"))
                    enlarged = Enlarge(slot, scale * (double)SlotLocator.UsualWidth / slot.PixelWidth);
                using var bitmap = enlarged;
                var result = await engine.RecognizeAsync(bitmap);
                var text = string.Join(" ", result.Lines.Select(l => l.Text));
                var accepted = recognised(text);
                if (accepted || texts[i].Length == 0) texts[i] = text;
                if (accepted) break;
            }
        }
        return texts;
    }

    private static SoftwareBitmap Enlarge(BitmapSource slot, double scale)
    {
        var width = (int)Math.Round(slot.PixelWidth * scale) + 2 * Padding;
        var height = (int)Math.Round(slot.PixelHeight * scale) + 2 * Padding;

        // Pad with the slot's own background colour so letters near the edge are still read.
        var corner = new byte[4];
        new FormatConvertedBitmap(slot, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(2, 2, 1, 1), corner, 4, 0);
        var background = new SolidColorBrush(Color.FromRgb(corner[2], corner[1], corner[0]));

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(background, null, new Rect(0, 0, width, height));
            context.DrawImage(slot, new Rect(Padding, Padding, slot.PixelWidth * scale, slot.PixelHeight * scale));
        }

        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var pixels = new byte[width * height * 4];
        target.CopyPixels(pixels, width * 4, 0);
        return SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Premultiplied);
    }
}
