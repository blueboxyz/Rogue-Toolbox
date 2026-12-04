using System.Buffers;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// A picture of the game as plain pixels (blue, green, red, unused), in memory that is borrowed and given back
/// when it is disposed. The game is looked at up to 60 times a second: a new WPF picture each time made Windows
/// imaging memory that WPF answers with a full garbage collection every few dozen pictures.
/// A WPF picture is only made (<see cref="ToBitmap"/>) when text has to be read, which is rare.
/// </summary>
public sealed class Picture : IDisposable
{
    private byte[]? _bytes;

    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 4;

    /// <summary>The pixels, row after row. May be longer than the picture.</summary>
    public byte[] Bytes => _bytes ?? throw new ObjectDisposedException(nameof(Picture));

    public Picture(int width, int height)
    {
        Width = width;
        Height = height;
        _bytes = ArrayPool<byte>.Shared.Rent(Math.Max(1, width * height * 4));
    }

    /// <summary>A copy of a WPF picture (tests, and the screen copy used when window capture fails).</summary>
    public static Picture From(BitmapSource image)
    {
        var source = image.Format == PixelFormats.Bgr32 || image.Format == PixelFormats.Bgra32
            ? image
            : new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var picture = new Picture(image.PixelWidth, image.PixelHeight);
        source.CopyPixels(picture.Bytes, picture.Stride, 0);
        return picture;
    }

    /// <summary>A WPF copy, for reading text and resizing. It stays usable after this picture is disposed.</summary>
    public BitmapSource ToBitmap()
    {
        var bitmap = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Bgr32, null, Bytes, Stride);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Copies a rectangle of it into <paramref name="target"/>, 4 bytes a pixel, rows packed together.</summary>
    public void CopyPixels(Int32Rect part, byte[] target)
    {
        var rowBytes = part.Width * 4;
        for (var row = 0; row < part.Height; row++)
            Buffer.BlockCopy(Bytes, (part.Y + row) * Stride + part.X * 4, target, row * rowBytes, rowBytes);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _bytes, null) is { } bytes) ArrayPool<byte>.Shared.Return(bytes);
    }
}
