using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>
/// System-wide keyboard and mouse button hooks. They listen, and pass every event on unchanged, except a macro
/// key that is to be kept from the game.
/// The hooks run on a thread of their own, so a busy window never holds up the mouse or keyboard of the whole PC.
/// The events and most questions below are still raised on the UI thread, in the order things happened; a
/// question the UI thread is too busy to answer in time counts as "no". Running keys are answered on the hook
/// thread itself, so a busy window never makes them late.
/// </summary>
public sealed class InputHooks : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyData { public uint VirtualKey, ScanCode, Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseData { public Native.Point At; public uint Data, Flags, Time; public IntPtr Extra; }

    private const int KeyboardHook = 13, MouseHook = 14;
    private const int KeyDown = 0x100, KeyUp = 0x101, SysKeyDown = 0x104, SysKeyUp = 0x105;
    private const int LeftDown = 0x201, LeftUp = 0x202, RightDown = 0x204, RightUp = 0x205;
    private const int MiddleDown = 0x207, MiddleUp = 0x208, SideDown = 0x20B, SideUp = 0x20C;
    private const uint Quit = 0x12;

    public event Action<int, int, bool>? KeyPressed;   // virtual key, scan code, extended
    public event Action<MacroKey>? OwnKeyPressed;      // the same, but never one a macro sent
    public event Action<int, int, bool>? Clicked;      // screen x, y, right button
    public event Action<int>? KeyReleased;             // scan code of a non-extended key
    public event Action? RightReleased;
    public event Action<bool>? OwnLeftButton;          // down or up, never the app's own clicks

    /// <summary>Asked as a key or button goes down: true keeps it, and its release, from everything else.</summary>
    public Func<MacroKey, bool>? ShouldBlock;

    /// <summary>
    /// Asked on the hook thread before <see cref="ShouldBlock"/>: false means no macro uses the key, so the
    /// window isn't asked and the key never waits for it. Unset, the window is always asked.
    /// </summary>
    public Func<MacroKey, bool>? MayBlock;

    /// <summary>
    /// Asked about each of your own key events, repeats included (scan code, extended, down): true keeps it from
    /// the game, because something else is sent in its place. Never asked about keys a program sent.
    /// Called on the hook thread, like <see cref="KeepKey"/>: running keys must not wait for a busy window.
    /// </summary>
    public Func<int, bool, bool, bool>? Intercept;

    /// <summary>
    /// Each key going down (virtual key, scan code, extended), auto-repeat not included, as it happens: called on
    /// the hook thread, before the key is asked about, so state the hook-thread questions read stays current.
    /// </summary>
    public Action<int, int, bool>? KeyDownNow;

    /// <summary>A mouse button going down, on the hook thread, the same way.</summary>
    public Action? ClickNow;

    /// <summary>The same for the left mouse button (down).</summary>
    public Func<bool, bool>? InterceptLeft;

    /// <summary>
    /// Asked about key events (scan code, extended, down), repeats included, that the app did not send itself,
    /// before anything else: true keeps it from everything, the rest of the app included. Called on the hook thread
    /// itself, without waiting for the UI thread, so it must be quick and safe there: Windows lets a key through
    /// when a hook takes too long, whatever it answers in the end.
    /// (Clicks can't be kept this way: games read the mouse directly. See <see cref="ClickFilter"/>.)
    /// </summary>
    public Func<int, bool, bool, bool>? KeepKey;

    // Only touched on the hook thread.
    private readonly HashSet<MacroKey> _blocked = [];
    private readonly HashSet<(uint, uint)> _held = [];

    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private readonly Thread _thread;
    private uint _threadId;
    // Kept in fields so the garbage collector doesn't free them while Windows still calls them.
    private Native.HookProc? _keyboardProc, _mouseProc;

    public InputHooks()
    {
        Exception? failed = null;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready, error => failed = error))
        {
            IsBackground = true,
            Name = "input hooks",
            // Windows waits for this thread on every key press and mouse move.
            Priority = ThreadPriority.Highest,
        };
        _thread.Start();
        ready.Wait();
        if (failed is not null) throw failed;
    }

    private void Run(ManualResetEventSlim ready, Action<Exception> fail)
    {
        _threadId = Native.GetCurrentThreadId();
        Native.PeekMessage(out _, IntPtr.Zero, 0, 0, 0);   // makes the message queue, so Dispose can reach it
        _keyboardProc = OnKeyboard;
        _mouseProc = OnMouse;
        var module = Native.GetModuleHandle(null);
        var keyboard = Native.SetWindowsHookEx(KeyboardHook, _keyboardProc, module, 0);
        var mouse = Native.SetWindowsHookEx(MouseHook, _mouseProc, module, 0);
        try
        {
            if (keyboard == IntPtr.Zero || mouse == IntPtr.Zero)
            {
                fail(new Win32Exception());
                ready.Set();
                return;
            }
            ready.Set();
            // Windows calls the hooks from inside this wait.
            while (Native.GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
        }
        finally
        {
            if (keyboard != IntPtr.Zero) Native.UnhookWindowsHookEx(keyboard);
            if (mouse != IntPtr.Zero) Native.UnhookWindowsHookEx(mouse);
        }
    }

    // Everything for the UI thread goes at the same priority as the questions, so it all stays in order.
    // Named, so the input delay log can tell when handling one of these is what keeps the window busy.
    private void Post(string what, Action action) => _ui.BeginInvoke(DispatcherPriority.Send, () =>
    {
        using (InputDelayLog.Doing(what)) action();
    });

    private bool Ask(Func<bool> question)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        var answer = UiQuestion.Ask(_ui, question, UiQuestion.Patience);
        // Windows may already have let the key or click through by then: worth knowing when things misbehave.
        if (waited.ElapsedMilliseconds >= SlowAnswerMs)
        {
            DiagnosticLog.Problem($"the window took {waited.ElapsedMilliseconds / 10 * 10}+ ms to answer the input hook");
            InputDelayLog.Note($"INPUT WAITED: a key or button held all input for {waited.ElapsedMilliseconds} ms");
        }
        return answer;
    }

    private const int SlowAnswerMs = 50;

    private IntPtr OnKeyboard(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && Keyboard(Marshal.PtrToStructure<KeyData>(lParam), (int)wParam)) return 1;
        }
        catch (Exception ex)
        {
            // An error here must never stop the keyboard: the key goes on as if nothing happened.
            DiagnosticLog.Problem($"keyboard hook: {ex.GetType().Name}: {ex.Message}");
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <returns>True to keep the key from everything else.</returns>
    private bool Keyboard(KeyData data, int message)
    {
        const int Injected = 0x10;
        var key = (data.ScanCode, data.Flags & 1);
        var down = message is KeyDown or SysKeyDown;
        var up = message is KeyUp or SysKeyUp;
        var extended = (data.Flags & 1) != 0;
        var macroKey = new MacroKey((int)data.ScanCode, extended);
        if (data.Extra != InputSender.Mark)
        {
            if ((down || up) && KeepKey?.Invoke(macroKey.ScanCode, extended, down) == true) return true;
            if (up && _blocked.Remove(macroKey)) return true;
            if (down && _blocked.Contains(macroKey)) return true;   // held down and repeating
            var ownPress = (data.Flags & Injected) == 0 && (down || up);
            // Only a key a macro uses is worth asking the window about: it may be busy.
            if (down && ShouldBlock is { } shouldBlock && MayBlock?.Invoke(macroKey) != false
                && Ask(() => shouldBlock(macroKey)))
            {
                _blocked.Add(macroKey);
                Post("handling a macro key", () => OwnKeyPressed?.Invoke(macroKey));
                return true;
            }
            if (ownPress && Intercept?.Invoke(macroKey.ScanCode, extended, down) == true) return true;
        }
        // The same keys the window hears about below, but now.
        if (down && !_held.Contains(key)) KeyDownNow?.Invoke((int)data.VirtualKey, (int)data.ScanCode, extended);
        if (up)
        {
            if (_held.Remove(key) && !extended) Post("handling a key release", () => KeyReleased?.Invoke((int)data.ScanCode));
        }
        else if (down && _held.Add(key))   // ignore auto-repeat
            Post("handling a key press", () =>
            {
                KeyPressed?.Invoke((int)data.VirtualKey, (int)data.ScanCode, extended);
                if (data.Extra != InputSender.Mark) OwnKeyPressed?.Invoke(macroKey);
            });
        return false;
    }

    private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (code >= 0 && Mouse(Marshal.PtrToStructure<MouseData>(lParam), (int)wParam)) return 1;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Problem($"mouse hook: {ex.GetType().Name}: {ex.Message}");
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <returns>True to keep the event from everything else.</returns>
    private bool Mouse(MouseData data, int message)
    {
        const uint Injected = 0x1;
        const int MouseMove = 0x200;
        var own = data.Extra != InputSender.Mark;
        // By far the most common event, so it never waits for the UI thread.
        if (message == MouseMove)
        {
            InputDelayLog.Moved(unchecked((int)((uint)Environment.TickCount - data.Time)));
            var drop = InputSender.MouseHeld && own && (data.Flags & Injected) == 0;
            if (drop) InputDelayLog.Dropped();
            return drop;
        }

        var right = message is RightDown or RightUp;
        var click = message is LeftDown or LeftUp or RightDown or RightUp;
        var ownClick = click && own && (data.Flags & Injected) == 0;
        if (ownClick && !right && InterceptLeft is { } interceptLeft && Ask(() => interceptLeft(message == LeftDown)))
        {
            // Kept from the game, but your finger still did it: the auto clicker and G tapping go by that.
            Post("handling a click", () => OwnLeftButton?.Invoke(message == LeftDown));
            return true;
        }
        if (message is MiddleDown or MiddleUp or SideDown or SideUp && own)
        {
            var button = new MacroKey(message is MiddleDown or MiddleUp ? MacroKeys.MiddleButton
                : (data.Data >> 16) == 1 ? MacroKeys.SideButton1 : MacroKeys.SideButton2, false);
            var down = message is MiddleDown or SideDown;
            if (!down && _blocked.Remove(button)) return true;
            if (down && _blocked.Contains(button)) return true;
            if (down && ShouldBlock is { } shouldBlock && Ask(() => shouldBlock(button)))
            {
                _blocked.Add(button);
                Post("handling a macro key", () => OwnKeyPressed?.Invoke(button));
                return true;
            }
            if (down) Post("handling a mouse button", () => OwnKeyPressed?.Invoke(button));
        }
        if (message == RightUp) Post("handling a click", () => RightReleased?.Invoke());
        if (message is LeftDown or RightDown)
        {
            var point = data.At;
            ClickNow?.Invoke();
            Post("handling a click", () => Clicked?.Invoke(point.X, point.Y, message == RightDown));
        }
        // After the click above, so that it has been dealt with first.
        if (message is LeftDown or LeftUp && own) Post("handling a click", () => OwnLeftButton?.Invoke(message == LeftDown));
        return false;
    }

    public void Dispose()
    {
        if (_threadId != 0) Native.PostThreadMessage(_threadId, Quit, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(1000);
    }
}
