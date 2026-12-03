using System.Buffers;
using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// OCR is far too slow to repeat for every slot several times a second, so each slot picture is read once.
/// A move dragged to another slot looks the same there and is recognised at once.
/// </summary>
public class SlotTextCache
{
    private const int Capacity = 200;
    private readonly List<(int Width, int Height, byte[] Grey, string Text)> _seen = [];

    /// <summary>How many times OCR has actually run. Used for testing the cache.</summary>
    public int Reads { get; private set; }

    /// <summary>The text of a slot picture that has been read before.</summary>
    public bool TryGet(BitmapSource image, Int32Rect slot, out string text)
    {
        // Asked for every slot on every look, so the memory for the comparison is borrowed.
        var grey = ArrayPool<byte>.Shared.Rent(slot.Width * slot.Height);
        try
        {
            Grey(image, slot, grey);
            return Find(grey, slot, out text);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(grey);
        }
    }

    public async Task<string> ReadAsync(BitmapSource image, Int32Rect slot, Func<string, bool> recognised)
    {
        var grey = new byte[slot.Width * slot.Height];   // kept in the cache
        Grey(image, slot, grey);
        if (Find(grey, slot, out var known)) return known;

        var text = (await HotbarScanner.ReadAsync(image, [slot], recognised))[0];
        Reads++;
        if (_seen.Count >= Capacity) _seen.RemoveAt(0);
        _seen.Add((slot.Width, slot.Height, grey, text));
        return text;
    }

    public void Clear() => _seen.Clear();

    private static void Grey(BitmapSource image, Int32Rect slot, byte[] grey)
    {
        // Screenshots are 32 bits per pixel; the green channel is brightness enough to compare by.
        var length = slot.Width * slot.Height;
        var pixels = ArrayPool<byte>.Shared.Rent(length * 4);
        image.CopyPixels(slot, pixels, slot.Width * 4, 0);
        for (var i = 0; i < length; i++) grey[i] = pixels[i * 4 + 1];
        ArrayPool<byte>.Shared.Return(pixels);
    }

    private bool Find(byte[] grey, Int32Rect slot, out string text)
    {
        foreach (var entry in _seen)
            if (entry.Width == slot.Width && entry.Height == slot.Height && Same(entry.Grey, grey))
            {
                text = entry.Text;
                return true;
            }
        text = "";
        return false;
    }

    // Allows a few stray pixels, but far fewer than one changed letter would make.
    private static bool Same(byte[] a, byte[] b)
    {
        var different = 0;
        for (var i = 0; i < a.Length; i++)
            if (Math.Abs(a[i] - b[i]) > 40 && ++different > 12)
                return false;
        return true;
    }
}
