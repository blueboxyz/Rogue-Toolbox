using System.Runtime.InteropServices;

namespace RogueToolbox;

/// <summary>Puts another program's window in front, which Windows does not always allow at the first asking.</summary>
internal static class ForegroundTaker
{
    private const int Restore = 9;

    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr window);

    /// <returns>True once this Roblox has the front.</returns>
    public static async Task<bool> RobloxAsync(RobloxWindow roblox, InputSender sender)
    {
        bool InFront() => GameWindow.FocusedInstance() == roblox.ProcessId;
        if (InFront()) return true;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (Native.IsIconic(roblox.Handle)) ShowWindow(roblox.Handle, Restore);
            await TakeAsync(roblox.Handle, sender, insist: attempt > 0);
            for (var i = 0; i < 20 && !InFront(); i++) await Task.Delay(50);
            if (!InFront()) continue;
            await Task.Delay(300);   // for the game to notice it has the keyboard
            if (InFront()) return true;
        }
        return false;
    }

    public static async Task TakeAsync(IntPtr window, InputSender sender, bool insist)
    {
        // Windows only lets the process that sent the last input take the front.
        sender.Nudge();
        await sender.Sent();
        Native.SetForegroundWindow(window);
        if (!insist) return;
        // Refused: share the input queue of whoever has the front for a moment, which lifts that.
        var front = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out _);
        var own = Native.GetCurrentThreadId();
        if (front == 0 || front == own || !AttachThreadInput(own, front, true)) return;
        try
        {
            BringWindowToTop(window);
            Native.SetForegroundWindow(window);
        }
        finally
        {
            AttachThreadInput(own, front, false);
        }
    }
}
