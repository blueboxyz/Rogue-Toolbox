using System.ComponentModel;
using System.Diagnostics;

namespace RogueToolbox;

/// <summary>One running Roblox with its window.</summary>
public record RobloxWindow(IntPtr Handle, int ProcessId, DateTime StartedUtc);

public static class RobloxWindows
{
    public const string ProcessName = "RobloxPlayerBeta";

    /// <summary>Every Roblox window now open, the oldest first.</summary>
    public static List<RobloxWindow> List()
    {
        var found = new List<RobloxWindow>();
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            using (process)
            {
                try
                {
                    if (process.MainWindowHandle != IntPtr.Zero)
                        found.Add(new RobloxWindow(process.MainWindowHandle, process.Id, process.StartTime.ToUniversalTime()));
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }   // closing, or refused
            }
        }
        return [.. found.OrderBy(w => w.StartedUtc)];
    }
}
