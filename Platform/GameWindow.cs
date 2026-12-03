using System.Diagnostics;
using System.Windows;

namespace RogueToolbox;

/// <summary>Finds out whether Roblox is in front, and where it is.</summary>
internal static class GameWindow
{
    // The last window asked about and the answer, swapped as one: the auto clicker asks from its own thread.
    // The answer is the Roblox process id, or 0 for any other window.
    private static volatile Tuple<IntPtr, int> _last = Tuple.Create(IntPtr.Zero, 0);

    /// <summary>True when one of the observed Roblox instances is in front.</summary>
    public static bool IsFocused() => FocusedInstance() != 0;

    /// <summary>The process id of the observed Roblox in front, or 0.</summary>
    public static int FocusedInstance()
    {
        var window = Native.GetForegroundWindow();
        var last = _last;
        if (window != last.Item1) _last = last = Tuple.Create(window, RobloxProcessOf(window));
        return last.Item2 != 0 && ObservedInstances.Includes(last.Item2) ? last.Item2 : 0;
    }

    private static int RobloxProcessOf(IntPtr window)
    {
        Native.GetWindowThreadProcessId(window, out var processId);
        try
        {
            using var process = Process.GetProcessById((int)processId);
            if (process.ProcessName.Equals(RobloxWindows.ProcessName, StringComparison.OrdinalIgnoreCase)) return (int)processId;
        }
        catch (ArgumentException) { }          // the process has already exited
        catch (InvalidOperationException) { }
        return 0;
    }

    /// <summary>
    /// True when a click now would land in the game: Roblox is in front and the mouse is over its picture, not
    /// over its title bar, the taskbar or another window.
    /// </summary>
    public static bool IsUnderMouse()
    {
        if (!IsFocused() || !Native.GetCursorPos(out var at)) return false;
        var area = Area();
        if (at.X < area.X || at.Y < area.Y || at.X >= area.X + area.Width || at.Y >= area.Y + area.Height) return false;
        const uint Root = 2;
        return Native.GetAncestor(Native.WindowFromPoint(at), Root) == Native.GetForegroundWindow();
    }

    /// <summary>Where a window's drawable area starts within the window as it is seen, frame included.</summary>
    public static (int X, int Y) OffsetInWindow(IntPtr window)
    {
        const int VisibleBounds = 9;
        var origin = new Native.Point();
        if (!Native.ClientToScreen(window, ref origin) || Native.DwmGetWindowAttribute(window, VisibleBounds, out var frame, 16) != 0)
            return (0, 0);
        return (Math.Max(0, origin.X - frame.Left), Math.Max(0, origin.Y - frame.Top));
    }

    /// <summary>The drawable area of Roblox if it is focused, otherwise the primary screen. Real pixels.</summary>
    public static Int32Rect Area() =>
        (IsFocused() ? AreaOf(Native.GetForegroundWindow()) : null)
        ?? new Int32Rect(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1));

    /// <summary>A window's drawable area on screen. Null when it has none, for example while minimized.</summary>
    public static Int32Rect? AreaOf(IntPtr window)
    {
        var origin = new Native.Point();
        return !Native.IsIconic(window) && Native.GetClientRect(window, out var rect) && Native.ClientToScreen(window, ref origin)
               && rect.Right > 0 && rect.Bottom > 0
            ? new Int32Rect(origin.X, origin.Y, rect.Right, rect.Bottom)
            : null;
    }
}
