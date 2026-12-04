using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// Pictures of the game. Normally of Roblox's own window, which leaves our overlay out of them. If Windows
/// can't do that here, the screen is copied instead and the overlay then has to be hidden from captures.
/// </summary>
/// <param name="fixedWindow">
/// Look at this window, in front or not, instead of whichever Roblox is focused. It is never read off the screen.
/// </param>
public sealed class GameCapture(IntPtr fixedWindow = default) : IDisposable
{
    private readonly object _lock = new();
    private WindowCapture? _window;
    private (int Width, int Height, (int, int) Offset) _shape;   // of the window when its capture started
    private int _failures;
    private bool _disposed;   // a look still running on another thread must not start a new capture

    /// <summary>True once window capture has proved not to work: the screen is being copied instead.</summary>
    public bool CopiesScreen => _failures >= 3;

    /// <param name="area">The game area on screen.</param>
    /// <param name="part">The wanted part, relative to the top left of that area.</param>
    /// <returns>Null when there is no picture yet. Dispose it when done.</returns>
    public Picture? Capture(Int32Rect area, Int32Rect part)
    {
        var onScreen = new Int32Rect(area.X + part.X, area.Y + part.Y, part.Width, part.Height);
        if (fixedWindow == IntPtr.Zero)
        {
            // Without the game in front (testing) there is no game window to capture.
            if (CopiesScreen || !GameWindow.IsFocused()) return ScreenCapture.Capture(onScreen);
        }
        else if (CopiesScreen) return null;

        lock (_lock)
        {
            if (_disposed) return null;
            try
            {
                var handle = fixedWindow != IntPtr.Zero ? fixedWindow : Native.GetForegroundWindow();
                // The window's picture includes its title bar and borders when it isn't full screen.
                var picture = GameWindow.OffsetInWindow(handle);

                // A capture that lives through a resize or maximise keeps the old title bar's height in its
                // pictures, which put everything a few pixels out. So each new shape gets a new capture.
                var shape = (area.Width, area.Height, picture);
                if (_window?.Window != handle || shape != _shape)
                {
                    _window?.Dispose();
                    _window = null;
                    _window = new WindowCapture(handle);
                    _shape = shape;
                }
                var result = _window.Capture(new Int32Rect(part.X + picture.X, part.Y + picture.Y, part.Width, part.Height));
                if (result is not null) _failures = 0;
                return result;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or InvalidCastException
                                           or PlatformNotSupportedException or ArgumentException)
            {
                _failures++;
                _window?.Dispose();
                _window = null;
                return null;
            }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _window?.Dispose();
            _window = null;
        }
    }
}
