using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

internal static class ScreenCapture
{
    public static BitmapSource Capture(Int32Rect area)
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

            var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            Native.DeleteObject(bitmap);
            Native.DeleteDC(memory);
            Native.ReleaseDC(IntPtr.Zero, screen);
        }
    }
}
