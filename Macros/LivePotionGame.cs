using System.Windows;

namespace RogueToolbox;

/// <summary>
/// The potion maker's view of one Roblox window: your clicks that show it where things are, and its own.
/// Nothing is pressed unless that window is in front and still the size it was when you showed it.
/// </summary>
internal sealed class LivePotionGame(RobloxWindow roblox, PotionHands hands, InputSender sender, Func<bool> canAct,
    Action<PotionPrompt> show) : IPotionGame
{
    private TaskCompletionSource<Spot>? _pick;
    private Int32Rect? _area;

    public void Show(PotionPrompt prompt) => show(prompt);

    public async Task<Spot> PickAsync(CancellationToken stop)
    {
        var pick = _pick = new TaskCompletionSource<Spot>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancel = stop.Register(() => pick.TrySetCanceled(stop));
        try
        {
            var spot = await pick.Task;
            _area = GameWindow.AreaOf(roblox.Handle);
            return spot;
        }
        finally
        {
            _pick = null;
        }
    }

    /// <summary>Your left button went down. Counts only on the game itself.</summary>
    public void Clicked()
    {
        if (_pick is null || GameWindow.FocusedInstance() != roblox.ProcessId || !GameWindow.IsUnderMouse()) return;
        var at = sender.Cursor;
        _pick.TrySetResult(new Spot((int)at.X, (int)at.Y));
    }

    public async Task<string?> AddAsync(string ingredient, Spot water, CancellationToken stop) =>
        await hands.TakeAsync(ingredient, stop) ?? await ClickAsync(water, stop);

    public Task<string?> PutAwayAsync(CancellationToken stop) => hands.PutAwayAsync(stop);

    public Task<string?> StirAsync(Spot stick, CancellationToken stop) => ClickAsync(stick, stop);

    private async Task<string?> ClickAsync(Spot spot, CancellationToken stop)
    {
        if (!Equals(GameWindow.AreaOf(roblox.Handle), _area)) return "the Roblox window moved or changed size";
        return await GameClick.AtAsync(sender, new Point(spot.X, spot.Y), canAct, exact: true, putBack: false, stop, aimMs: 20, holdMs: 25);
    }
}
