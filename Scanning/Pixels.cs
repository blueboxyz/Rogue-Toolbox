using System.Buffers;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// A picture's pixels as blue, green, red, alpha. The scans run many times a second, so the memory is borrowed
/// and given back (dispose it) instead of being made anew each time. It may be longer than the picture.
/// </summary>
internal readonly struct Pixels : IDisposable
{
    public readonly byte[] Bytes;

    public Pixels(BitmapSource image)
    {
        // Captures are already laid out like this; converting them would only copy them once more.
        var source = image.Format == PixelFormats.Bgr32 || image.Format == PixelFormats.Bgra32
            ? image
            : new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        int stride = image.PixelWidth * 4, length = stride * image.PixelHeight;
        Bytes = ArrayPool<byte>.Shared.Rent(length);
        source.CopyPixels(Bytes, stride, 0);
    }

    public void Dispose() => ArrayPool<byte>.Shared.Return(Bytes);
}
