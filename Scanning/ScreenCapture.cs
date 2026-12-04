using System.Runtime.InteropServices;
using System.Windows;

namespace RogueToolbox;

/// <summary>A copy of part of the screen, overlay and all. Used when the game window itself can't be captured.</summary>
public static class ScreenCapture
{
    public static Picture Capture(Int32Rect area)
    {
        const uint SourceCopy = 0x00CC0020;
        var screen = Native.GetDC(IntPtr.Zero);
        var memory = Native.CreateCompatibleDC(screen);
        var bitmap = Native.CreateCompatibleBitmap(screen, area.Width, area.Height);
        try
        {
            var previous = Native.SelectObject(memory, bitmap);
            var copied = Native.BitBlt(memory, 0, 0, area.Width, area.Height, screen, area.X, area.Y, SourceCopy);
            Native.SelectObject(memory, previous);
            if (!copied) throw new InvalidOperationException("Windows refused the screen capture.");

            // Straight into borrowed memory, top row first, 32 bits a pixel.
            var picture = new Picture(area.Width, area.Height);
            var header = new Native.BitmapInfoHeader
            {
                Size = Marshal.SizeOf<Native.BitmapInfoHeader>(), Width = area.Width, Height = -area.Height,
                Planes = 1, BitCount = 32,
            };
            if (Native.GetDIBits(memory, bitmap, 0, (uint)area.Height, picture.Bytes, ref header, 0) != area.Height)
            {
                picture.Dispose();
                throw new InvalidOperationException("Windows refused the screen capture.");
            }
            return picture;
        }
        finally
        {
            Native.DeleteObject(bitmap);
            Native.DeleteDC(memory);
            Native.ReleaseDC(IntPtr.Zero, screen);
        }
    }
}
