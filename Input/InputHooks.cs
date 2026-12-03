using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>
/// System-wide keyboard and mouse button hooks. They listen, and pass every event on unchanged, except a macro
/// key that is to be kept from the game.
/// Events are raised on the UI thread, in the order they happened.
/// </summary>
internal sealed class InputHooks : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyData { public uint VirtualKey, ScanCode, Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseData { public Native.Point At; public uint Data, Flags, Time; public IntPtr Extra; }

    private const int KeyboardHook = 13, MouseHook = 14;
    private const int KeyDown = 0x100, KeyUp = 0x101, SysKeyDown = 0x104, SysKeyUp = 0x105;
    private const int LeftDown = 0x201, LeftUp = 0x202, RightDown = 0x204, RightUp = 0x205;
    private const int MiddleDown = 0x207, MiddleUp = 0x208, SideDown = 0x20B, SideUp = 0x20C;

    public event Action<int, int, bool>? KeyPressed;   // virtual key, scan code, extended
    public event Action<MacroKey>? OwnKeyPressed;      // the same, but never one a macro sent
    public event Action<int, int, bool>? Clicked;      // screen x, y, right button
    public event Action<int>? KeyReleased;             // scan code of a non-extended key
    public event Action? RightReleased;
    public event Action<bool>? OwnLeftButton;          // down or up, never the app's own clicks

    /// <summary>Asked as a key or button goes down: true keeps it, and its release, from everything else.</summary>
    public Func<MacroKey, bool>? ShouldBlock;

    /// <summary>
    /// Asked about each of your own key events, repeats included (scan code, extended, down): true keeps it from
    /// the game, because something else is sent in its place. Never asked about keys a program sent.
    /// </summary>
    public Func<int, bool, bool, bool>? Intercept;

    /// <summary>The same for the left mouse button (down).</summary>
    public Func<bool, bool>? InterceptLeft;

    private readonly HashSet<MacroKey> _blocked = [];
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly HashSet<(uint, uint)> _held = [];
    // Kept in fields so the garbage collector doesn't free them while Windows still calls them.
    private readonly Native.HookProc _keyboardProc, _mouseProc;
    private readonly IntPtr _keyboard, _mouse;

    public InputHooks()
    {
        _keyboardProc = OnKeyboard;
        _mouseProc = OnMouse;
        var module = Native.GetModuleHandle(null);
        _keyboard = Native.SetWindowsHookEx(KeyboardHook, _keyboardProc, module, 0);
        _mouse = Native.SetWindowsHookEx(MouseHook, _mouseProc, module, 0);
        if (_keyboard == IntPtr.Zero || _mouse == IntPtr.Zero) throw new Win32Exception();
    }

    private IntPtr OnKeyboard(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var data = Marshal.PtrToStructure<KeyData>(lParam);
            var key = (data.ScanCode, data.Flags & 1);
            var message = (int)wParam;
            if (data.Extra != InputSender.Mark &&
                Block(new MacroKey((int)data.ScanCode, (data.Flags & 1) != 0), message is KeyDown or SysKeyDown, message is KeyUp or SysKeyUp))
                return 1;
            const int Injected = 0x10;
            if (data.Extra != InputSender.Mark && (data.Flags & Injected) == 0 && message is KeyDown or SysKeyDown or KeyUp or SysKeyUp
                && Intercept?.Invoke((int)data.ScanCode, (data.Flags & 1) != 0, message is KeyDown or SysKeyDown) == true)
                return 1;
            if (message is KeyUp or SysKeyUp)
            {
                if (_held.Remove(key) && (data.Flags & 1) == 0)
                    _dispatcher.BeginInvoke(() => KeyReleased?.Invoke((int)data.ScanCode));
            }
            else if (message is KeyDown or SysKeyDown && _held.Add(key))   // ignore auto-repeat
                _dispatcher.BeginInvoke(() =>
                {
                    KeyPressed?.Invoke((int)data.VirtualKey, (int)data.ScanCode, (data.Flags & 1) != 0);
                    if (data.Extra != InputSender.Mark)
                        OwnKeyPressed?.Invoke(new MacroKey((int)data.ScanCode, (data.Flags & 1) != 0));
                });
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        var message = (int)wParam;
        const uint Injected = 0x1;
        const int MouseMove = 0x200;
        if (code >= 0 && message == MouseMove && InputSender.MouseHeld
            && Marshal.PtrToStructure<MouseData>(lParam) is var moving && moving.Extra != InputSender.Mark
            && (moving.Flags & Injected) == 0)
            return 1;
        if (code >= 0 && message is LeftDown or LeftUp && InterceptLeft is not null
            && Marshal.PtrToStructure<MouseData>(lParam) is var left && left.Extra != InputSender.Mark && (left.Flags & Injected) == 0
            && InterceptLeft(message == LeftDown))
        {
            // Kept from the game, but your finger still did it: the auto clicker and G tapping go by that.
            _dispatcher.BeginInvoke(() => OwnLeftButton?.Invoke(message == LeftDown));
            return 1;
        }
        if (code >= 0 && message is MiddleDown or MiddleUp or SideDown or SideUp)
        {
            var data = Marshal.PtrToStructure<MouseData>(lParam);
            var button = new MacroKey(message is MiddleDown or MiddleUp ? MacroKeys.MiddleButton
                : (data.Data >> 16) == 1 ? MacroKeys.SideButton1 : MacroKeys.SideButton2, false);
            if (data.Extra != InputSender.Mark)
            {
                var down = message is MiddleDown or SideDown;
                if (Block(button, down, !down)) return 1;
                if (down) _dispatcher.BeginInvoke(() => OwnKeyPressed?.Invoke(button));
            }
        }
        if (code >= 0 && message == RightUp) _dispatcher.BeginInvoke(() => RightReleased?.Invoke());
        if (code >= 0 && message is LeftDown or RightDown)
        {
            var point = Marshal.PtrToStructure<Native.Point>(lParam);
            _dispatcher.BeginInvoke(() => Clicked?.Invoke(point.X, point.Y, message == RightDown));
        }
        // After the click above, so that it has been dealt with first.
        if (code >= 0 && message is LeftDown or LeftUp && Marshal.PtrToStructure<MouseData>(lParam).Extra != InputSender.Mark)
            _dispatcher.BeginInvoke(() => OwnLeftButton?.Invoke(message == LeftDown));
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <summary>
    /// True when this event is to go no further. A blocked key still starts its macro, but the rest of the app,
    /// like the game, never hears of it.
    /// </summary>
    private bool Block(MacroKey key, bool down, bool up)
    {
        if (up) return _blocked.Remove(key);
        if (!down) return false;
        if (_blocked.Contains(key)) return true;   // held down and repeating
        if (ShouldBlock?.Invoke(key) != true) return false;
        _blocked.Add(key);
        _dispatcher.BeginInvoke(() => OwnKeyPressed?.Invoke(key));
        return true;
    }

    public void Dispose()
    {
        Native.UnhookWindowsHookEx(_keyboard);
        Native.UnhookWindowsHookEx(_mouse);
    }
}
