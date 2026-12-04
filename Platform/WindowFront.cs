using System.Windows;
using System.Windows.Interop;

namespace RogueToolbox;

/// <summary>Brings one of the app's windows to the front while another program has the keyboard.</summary>
internal static class WindowFront
{
    /// <summary>Restores the window if it is minimized and gives it the keyboard.</summary>
    public static async Task BringAsync(Window window, InputSender sender)
    {
        if (window.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(window);
        // Windows only lets the process that sent the last input take the front.
        sender.Nudge();
        await sender.Sent();
        window.Activate();
        Native.SetForegroundWindow(new WindowInteropHelper(window).Handle);
    }
}
