namespace RogueToolbox;

/// <summary>
/// The day farm's view of one Roblox window. It is looked at whether it is in front or not; keys are only sent
/// once it is.
/// </summary>
internal sealed class LiveFarmGame(RobloxWindow roblox, InputSender sender, MacroRunner runner, FarmSitter sitter,
    MacroStore store, Action<bool> uncover) : IFarmGame, IDisposable
{
    private readonly GameCapture _capture = new(roblox.Handle);
    private IntPtr _back;   // what had the front before it was taken

    private bool InFront => GameWindow.FocusedInstance() == roblox.ProcessId;

    public async Task<bool> FocusAsync()
    {
        if (InFront) return true;
        _back = Native.GetForegroundWindow();
        return await ForegroundTaker.RobloxAsync(roblox, sender);
    }

    public async Task ReleaseAsync()
    {
        var back = _back;
        _back = IntPtr.Zero;
        // Only when Roblox still has the front: if you have gone somewhere else meanwhile, you stay there.
        if (back == IntPtr.Zero || back == roblox.Handle || !InFront) return;
        await ForegroundTaker.TakeAsync(back, sender, insist: false);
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
