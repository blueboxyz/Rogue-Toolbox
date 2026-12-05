using System.Runtime.InteropServices;

namespace RogueToolbox;

/// <summary>
/// The day farm's view of one Roblox window. It is looked at whether it is in front or not; keys are only sent
/// once it is.
/// </summary>
internal sealed class LiveFarmGame(RobloxWindow roblox, InputSender sender, MacroRunner runner, FarmSitter sitter,
    MacroStore store, Action<bool> uncover) : IFarmGame, IDisposable
{
    private const int Restore = 9;
    private readonly GameCapture _capture = new(roblox.Handle);

    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);

    private IntPtr _back;   // what had the front before it was taken

    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr window);

    private bool InFront => GameWindow.FocusedInstance() == roblox.ProcessId;

    public async Task<bool> FocusAsync()
    {
        if (InFront) return true;
        _back = Native.GetForegroundWindow();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (Native.IsIconic(roblox.Handle)) ShowWindow(roblox.Handle, Restore);
            await TakeFrontAsync(roblox.Handle, insist: attempt > 0);
            for (var i = 0; i < 20 && !InFront; i++) await Task.Delay(50);
            if (!InFront) continue;
            await Task.Delay(300);   // for the game to notice it has the keyboard
            if (InFront) return true;
        }
        return false;
    }

    public async Task ReleaseAsync()
    {
        var back = _back;
        _back = IntPtr.Zero;
        // Only when Roblox still has the front: if you have gone somewhere else meanwhile, you stay there.
        if (back == IntPtr.Zero || back == roblox.Handle || !InFront) return;
        await TakeFrontAsync(back, insist: false);
    }

    private async Task TakeFrontAsync(IntPtr window, bool insist)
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

    public async Task<FarmLook?> LookAsync()
    {
        if (GameWindow.AreaOf(roblox.Handle) is not { } area) return null;
        return await Task.Run(() =>
        {
            try
            {
                using var image = _capture.Capture(area, HealthBarFinder.SearchArea(area.Width, area.Height));
                if (image is null) return null;
                if (HealthBarFinder.Find(image) is not { } bar) return new FarmLook(false, null);
                var digits = DayCounterReader.Read(image, bar);
                return new FarmLook(true, digits is null ? null
                    : new DaySight(digits, (area.Width, area.Height), () => DayCounterReader.NumberAsync(digits)));
            }
            catch (InvalidOperationException)
            {
                return null;   // Windows refused this picture
            }
        });
    }

    public async Task<bool> PressMenuAsync(CancellationToken stop)
    {
        // Another macro has the keyboard just now.
        if (runner.Running || !InFront) return false;
        stop.ThrowIfCancellationRequested();
        runner.UiKey = store.UiKey;
        runner.StepDelayMs = store.StepDelayMs;
        return await runner.PressMenuAsync(() => InFront, stop);
    }

    public async Task<string?> SitAsync(CancellationToken stop)
    {
        // The app's own windows can be on top of the game, where they would take the click.
        uncover(true);
        try
        {
            return await sitter.SitAsync(stop);
        }
        finally
        {
            uncover(false);
        }
    }

    public void Dispose() => _capture.Dispose();
}
