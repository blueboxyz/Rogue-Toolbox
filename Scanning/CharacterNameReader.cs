using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>Your character's name, as the game writes it in white above the left end of the health bar.</summary>
public static class CharacterNameReader
{
    private const double UsualBarWidth = 402;   // the inside of the health bar at 1920x1080

    /// <returns>The name, or null when it can't be read. Must be called on the UI thread.</returns>
    public static async Task<string?> ReadAsync(Picture picture, HealthBar bar)
    {
        var scale = bar.Inside.Width / UsualBarWidth;
        var left = Math.Max(0, bar.Inside.X - (int)(4 * scale));
        var top = Math.Max(0, bar.Inside.Y - (int)Math.Round(24 * scale));
        var width = Math.Min(picture.Width - left, (int)(bar.Inside.Width * 0.75));
        var height = bar.Inside.Y - (int)Math.Round(5 * scale) - top;
        if (width < 20 || height < 8) return null;

        // Only the white of the lettering, black on white: the scenery behind it would be read too.
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var from = (top + y) * picture.Stride + (left + x) * 4;
            var low = Math.Min(picture.Bytes[from], Math.Min(picture.Bytes[from + 1], picture.Bytes[from + 2]));
            var value = (byte)Math.Clamp((215 - low) * 4, 0, 255);
            var to = (y * width + x) * 4;
            (pixels[to], pixels[to + 1], pixels[to + 2], pixels[to + 3]) = (value, value, value, (byte)255);
        }
        var ink = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        var text = (await HotbarScanner.ReadAsync(ink, [new Int32Rect(0, 0, width, height)], t => Tidy(t) is not null))[0];
        return Tidy(text);
    }

    /// <summary>The words of a reading, each with a capital. Null when it doesn't look like a name.</summary>
    public static string? Tidy(string read)
    {
        var words = read.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string(w.Where(c => char.IsLetter(c) || c is '\'' or '-').ToArray()))
            .Where(w => w.Length > 1).ToList();
        var name = string.Join(' ', words.Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
        return name.Length >= 3 ? name : null;
    }
}
