using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>
/// Presses keys and clicks for macros, the auto clicker and running. Nothing else in the app sends input.
/// The UI thread never sends anything itself: Windows holds the sender until the input hooks have seen what was
/// sent, and the hooks may just then be waiting for the UI thread to say what to do with a key of yours. Each
/// would wait for the other, with the whole PC's mouse and keys behind them. So what the UI thread sends goes,
/// in order, from a thread of its own.
/// </summary>
internal sealed class InputSender : IMacroInput, IClickInput
{
    /// <summary>Stamped on everything sent from here, so the app can tell it from your own presses.</summary>
    public static readonly IntPtr Mark = 0x52484C50;

    private const uint Mouse = 0, Keyboard = 1;
    private const uint Extended = 0x1, KeyUp = 0x2, ScanCode = 0x8;
    private const uint Move = 0x1, MouseLeftDown = 0x2, MouseLeftUp = 0x4, RightDown = 0x8, RightUp = 0x10, WheelFlag = 0x800;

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
        InputDelayLog.Note($"app moved the mouse to {screen.X:0},{screen.Y:0}");
        GlideTo(screen);
    }

    /// <summary>The same without a line in the delay log: the many small steps of a glide would fill it.</summary>
    public void GlideTo(Point screen)
    {
        InTurn(() =>
        {
            SetCursorPos((int)screen.X, (int)screen.Y);
            // Roblox notices movement, not the cursor having been placed: nudge it there and back.
            SendNow(MouseEvent(Move, 1), MouseEvent(Move, -1));
        });
    }

    public void MoveBy(int right)
    {
        InputDelayLog.Note($"app turned the mouse by {right}");
        Send(MouseEvent(Move, right));
    }

    /// <summary>A mouse event that moves and presses nothing, so that this app was the last to send input.</summary>
    public void Nudge() => Send(MouseEvent(Move));

    /// <summary>Done once everything asked for so far has been sent.</summary>
    public Task Sent() => InTurn(() => { });

    public async Task PressKeyAsync(MacroKey key, int holdMs)
    {
        var flags = ScanCode | (key.Extended ? Extended : 0);
        // The hold is counted from when the key has really gone down.
        await Send(KeyEvent(key.ScanCode, flags));
        try { await Task.Delay(holdMs); }
        finally { await Send(KeyEvent(key.ScanCode, flags | KeyUp)); }
    }

    /// <summary>One key down or up, for running.</summary>
    public void Key(int scanCode, bool extended, bool down) =>
        Send(KeyEvent(scanCode, ScanCode | (extended ? Extended : 0) | (down ? 0 : KeyUp)));

    public async Task ClickAsync(bool right, int holdMs)
    {
        await Send(MouseEvent(right ? RightDown : MouseLeftDown));
        try { await Task.Delay(holdMs); }
        finally { await Send(MouseEvent(right ? RightUp : MouseLeftUp)); }
    }

    public void LeftDown() => Send(MouseEvent(MouseLeftDown));

    /// <summary>The right button held down and let go again, for turning a game's camera by dragging.</summary>
    public void RightButtonDown() => Send(MouseEvent(RightDown));

    public void RightButtonUp() => Send(MouseEvent(RightUp));

    /// <summary>Turns the mouse wheel: negative notches are towards you, which zooms a game camera out.</summary>
    public Task Wheel(int notches) => Send(new Input
    {
        Type = Mouse,
        Data = new Payload { Mouse = new MouseInput { Flags = WheelFlag, Data = unchecked((uint)(120 * notches)), Extra = Mark } },
    });

    public void LeftUp() => Send(MouseEvent(MouseLeftUp));

    private static Input MouseEvent(uint flags, int dx = 0) =>
        new() { Type = Mouse, Data = new Payload { Mouse = new MouseInput { X = dx, Flags = flags, Extra = Mark } } };

    private static Input KeyEvent(int scan, uint flags) =>
        new() { Type = Keyboard, Data = new Payload { Key = new KeyInput { Scan = (ushort)scan, Flags = flags, Extra = Mark } } };

    /// <summary>What has been pressed from here and not let go yet.</summary>
    public static HeldInput Held { get; } = new();

    /// <summary>Lets go of every key and button pressed from here. For a crash: nothing may stay held in the game.</summary>
    public static void ReleaseAll()
    {
        Interlocked.Exchange(ref _mouseHeldUntil, 0);
        var ups = Held.TakeAll().Select(item => item.IsMouse
            ? MouseEvent(item.Right ? RightUp : MouseLeftUp)
            : KeyEvent(item.ScanCode, ScanCode | (item.Extended ? Extended : 0) | KeyUp)).ToArray();
        if (ups.Length > 0) Send(ups);
        Drain();   // the app may be about to end
    }

    /// <summary>Waits, for a moment at most, until what is still to be sent has gone. For when the app ends.</summary>
    public static void Drain()
    {
        if (Thread.CurrentThread != Sender) InTurn(() => { }).Wait(DrainMs);
    }

    private const int DrainMs = 500;

    private static readonly BlockingCollection<(Action Send, TaskCompletionSource Done)> Waiting = [];
    private static readonly Thread Sender = StartSender();

    private static Thread StartSender()
    {
        var thread = new Thread(() =>
        {
            foreach (var (send, done) in Waiting.GetConsumingEnumerable())
            {
                try
                {
                    send();
                    done.SetResult();
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Problem($"sending input: {ex.GetType().Name}: {ex.Message}");
                    done.SetException(ex);
                }
            }
        }) { IsBackground = true, Name = "input sender", Priority = ThreadPriority.AboveNormal };
        thread.Start();
        return thread;
    }

    private static Task InTurn(Action send)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Waiting.Add((send, done));
        return done.Task;
    }

    // The auto clicker's and running's own threads send at once: they keep their own time, and the UI thread
    // stays free to answer the hooks while they do.
    private static Task Send(params Input[] inputs)
    {
        foreach (var input in inputs) Note(input);   // at once, so that ReleaseAll knows of it
        if (Dispatcher.FromThread(Thread.CurrentThread) is not null) return InTurn(() => SendNow(inputs));
        SendNow(inputs);
        return Task.CompletedTask;
    }

    private static void SendNow(params Input[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());

    private static void Note(Input input)
    {
        if (input.Type == Keyboard)
        {
            var key = input.Data.Key;
            Held.Key(key.Scan, (key.Flags & Extended) != 0, (key.Flags & KeyUp) == 0);
            return;
        }
        var flags = input.Data.Mouse.Flags;
        if ((flags & (MouseLeftDown | MouseLeftUp)) != 0) Held.Button(false, (flags & MouseLeftDown) != 0);
        if ((flags & (RightDown | RightUp)) != 0) Held.Button(true, (flags & RightDown) != 0);
    }
}
