using System.Runtime.InteropServices;
using System.Windows;

namespace RogueToolbox;

/// <summary>Presses keys and clicks for macros, the auto clicker and running. Nothing else in the app sends input.</summary>
internal sealed class InputSender : IMacroInput, IClickInput
{
    /// <summary>Stamped on everything sent from here, so the app can tell it from your own presses.</summary>
    public static readonly IntPtr Mark = 0x52484C50;

    private const uint Mouse = 0, Keyboard = 1;
    private const uint Extended = 0x1, KeyUp = 0x2, ScanCode = 0x8;
    private const uint Move = 0x1, MouseLeftDown = 0x2, MouseLeftUp = 0x4, RightDown = 0x8, RightUp = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyInput { public ushort VirtualKey, Scan; public uint Flags, Time; public IntPtr Extra; }

    // One of the two, in the same space; the mouse one is the larger.
    [StructLayout(LayoutKind.Explicit)]
    private struct Payload
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyInput Key;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public Payload Data; }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);

    // Never for longer than this, whatever happens to the macro: a mouse that stays stuck is far worse.
    private const int LongestHoldMs = 3000;
    private static long _mouseHeldUntil;

    /// <summary>Asked by the mouse hook: your own movement is to be dropped just now.</summary>
    public static bool MouseHeld => Environment.TickCount64 < Interlocked.Read(ref _mouseHeldUntil);

    public void HoldMouse(bool hold) =>
        Interlocked.Exchange(ref _mouseHeldUntil, hold ? Environment.TickCount64 + LongestHoldMs : 0);

    public Point Cursor => Native.GetCursorPos(out var at) ? new Point(at.X, at.Y) : default;

    public void MoveTo(Point screen)
    {
        SetCursorPos((int)screen.X, (int)screen.Y);
        // Roblox notices movement, not the cursor having been placed: nudge it there and back.
        Send(MouseEvent(Move, 1), MouseEvent(Move, -1));
    }

    public async Task PressKeyAsync(MacroKey key, int holdMs)
    {
        var flags = ScanCode | (key.Extended ? Extended : 0);
        Send(KeyEvent(key.ScanCode, flags));
        try { await Task.Delay(holdMs); }
        finally { Send(KeyEvent(key.ScanCode, flags | KeyUp)); }
    }

    /// <summary>One key down or up, for running.</summary>
    public void Key(int scanCode, bool extended, bool down) =>
        Send(KeyEvent(scanCode, ScanCode | (extended ? Extended : 0) | (down ? 0 : KeyUp)));

    public async Task ClickAsync(bool right, int holdMs)
    {
        Send(MouseEvent(right ? RightDown : MouseLeftDown));
        try { await Task.Delay(holdMs); }
        finally { Send(MouseEvent(right ? RightUp : MouseLeftUp)); }
    }

    public void LeftDown() => Send(MouseEvent(MouseLeftDown));

    public void LeftUp() => Send(MouseEvent(MouseLeftUp));

    private static Input MouseEvent(uint flags, int dx = 0) =>
        new() { Type = Mouse, Data = new Payload { Mouse = new MouseInput { X = dx, Flags = flags, Extra = Mark } } };

    private static Input KeyEvent(int scan, uint flags) =>
        new() { Type = Keyboard, Data = new Payload { Key = new KeyInput { Scan = (ushort)scan, Flags = flags, Extra = Mark } } };

    private static void Send(params Input[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
}
