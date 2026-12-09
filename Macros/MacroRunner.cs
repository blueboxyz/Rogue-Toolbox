using System.Windows;

namespace RogueToolbox;

/// <summary>What a macro needs to know about the game.</summary>
public interface IMacroGame
{
    /// <summary>Roblox is in front, in a place the app works in, with its hotbar showing.</summary>
    bool CanRun { get; }

    /// <summary>Roblox is still in front, whatever it is showing.</summary>
    bool InFront { get; }

    bool InventoryOpen { get; }

    /// <summary>Where an inventory card is on screen, or null while no card has that name.</summary>
    Int32Rect? FindItem(string name);

    /// <summary>There is a card here, whether or not it has been read.</summary>
    bool CardAt(Point screen);

    /// <summary>Goes up each time the inventory has been looked at again.</summary>
    int InventoryLooks { get; }

    Int32Rect Area { get; }
}

/// <summary>The keyboard and mouse a macro uses.</summary>
public interface IMacroInput
{
    Point Cursor { get; }
    void MoveTo(Point screen);
    /// <summary>Moves the mouse sideways from wherever it is, which turns the camera while it is locked.</summary>
    void MoveBy(int right);
    /// <summary>Done once what was asked for has reached Windows.</summary>
    Task Sent() => Task.CompletedTask;
    Task PressKeyAsync(MacroKey key, int holdMs);
    Task ClickAsync(bool right, int holdMs);
    /// <summary>While held, your own mouse movement is not let through.</summary>
    void HoldMouse(bool hold);
}

/// <summary>
/// Runs one macro at a time, once through. It never repeats by itself, and stops as soon as the game is no
/// longer in front, a step can't be done, or <see cref="Stop"/> is called.
/// </summary>
public class MacroRunner(IMacroGame game, IMacroInput input)
{
    private const int SettleMs = 20;       // for the game to see where the mouse got to: a frame and a bit
    private const int PatienceMs = 1500;   // for the inventory or a card to show up
    private const int HoldMs = 25;         // long enough for the game to see a button go down
    private const int PollMs = 4;          // how often something awaited on screen is asked about
    private const int ExactKeyHoldMs = 30, ExactClickHoldMs = 0;
    private const int UiPauseMs = 60;      // for the game to select the button, and to take the press
    private const int LockLookMs = 50;     // for the game to pull the mouse back, also when it runs slowly
    private CancellationTokenSource? _stop;

    public MacroKey InventoryKey { get; set; } = new(MacroKeys.Backquote, false);
    public MacroKey ShiftLockKey { get; set; } = new(MacroKeys.LeftShift, false);

    /// <summary>Roblox's key for switching UI navigation on and off.</summary>
    public MacroKey UiKey { get; set; } = new(MacroKeys.Backslash, false);

    /// <summary>The pause between steps, so the game has a frame to react.</summary>
    public int StepDelayMs { get; set; } = 20;

    public bool Running => _stop is not null;

    public void Stop() => _stop?.Cancel();

    private sealed class Failed(string reason) : Exception(reason);

    /// <returns>A line saying how it went, or null when another macro is still running.</returns>
    public async Task<string?> RunAsync(Macro macro)
    {
        if (Running) return null;
        if (macro.Problem() is { } problem) return $"{macro.Name}: {problem}";
        if (!game.CanRun) return null;

        using var stop = _stop = new CancellationTokenSource();
        var start = input.Cursor;
        var unlocked = false;   // Shiftlock was switched off to reach a card, and must go back on
        var moved = false;      // the mouse is only put back if the macro took it away
        var keyHold = macro.ExactTiming ? ExactKeyHoldMs : HoldMs;
        var clickHold = macro.ExactTiming ? ExactClickHoldMs : HoldMs;
        try
        {
            for (var index = 0; index < macro.Steps.Count; index++)
            {
                var step = macro.Steps[index];
                Check(stop.Token);
                // Held from the start while a card or button is still to be clicked, so that your own movement
                // can't make it press something else. Not during the macro's own waits.
                // Also while turning, or your own movement would add to it.
                input.HoldMouse(step.Action == MacroAction.Turn180
                                || (step.Action != MacroAction.Wait && AimsLater(macro.Steps, index)));
                var value = step.Value.Trim();
                switch (step.Action)
                {
                    case MacroAction.OpenInventory:
                        await SetInventoryAsync(true, stop.Token);
                        break;
                    case MacroAction.CloseInventory:
                        await SetInventoryAsync(false, stop.Token);
                        break;
                    case MacroAction.LeftClickItem:
                    case MacroAction.RightClickItem:
                        moved = true;
                        unlocked |= await ClickItemAsync(value, step.Action == MacroAction.RightClickItem, stop.Token);
                        break;
                    case MacroAction.ClickMenu:
                        await MenuAsync(() => game.CanRun, () => game.InFront, stop.Token);
                        break;
                    case MacroAction.PressSlot:
                        await input.PressKeyAsync(new MacroKey(MacroKeys.Slot(value)!.Value, false), keyHold);
                        break;
                    case MacroAction.PressKey:
                        // A camera turn is taken the moment the key goes down, so with exact timing it is tapped
                        // like AutoHotkey's Send: several turns in a row cost no time.
                        var named = MacroKeys.Named(value)!.Value;
                        await input.PressKeyAsync(new MacroKey(named, false),
                            macro.ExactTiming && MacroKeys.TurnsCamera(named) ? 0 : keyHold);
                        break;
                    case MacroAction.LeftClick:
                    case MacroAction.RightClick:
                        // Only moved back, never nudged where it is: that could turn the camera.
                        if (moved) input.MoveTo(start);
                        await input.ClickAsync(step.Action == MacroAction.RightClick, clickHold);
                        break;
                    case MacroAction.Turn180:
                        moved = true;
                        await TurnAsync(int.Parse(value), stop.Token);
                        break;
                    case MacroAction.Wait:
                        await Task.Delay(int.Parse(value), stop.Token);
                        break;
                }
                if (!macro.ExactTiming && !SeenToBeDone(macro.Steps, index)) await Task.Delay(StepDelayMs, stop.Token);
            }
            return $"{macro.Name}: done.";
        }
        catch (Failed failed)
        {
            return $"{macro.Name} stopped: {failed.Message}";
        }
        catch (OperationCanceledException)
        {
            return $"{macro.Name} stopped.";
        }
        finally
        {
            // Put things back, but never send anything to another window.
            if (game.CanRun)
            {
                if (unlocked) await input.PressKeyAsync(ShiftLockKey, HoldMs);
                if (moved) input.MoveTo(start);
                await input.Sent();   // not let go of the mouse before it is back
            }
            input.HoldMouse(false);
            _stop = null;
        }
    }

    // From this step on, something is still to be clicked in a particular place.
    private static bool AimsLater(List<MacroStep> steps, int index) => steps.Skip(index).Any(s =>
        s.Action is MacroAction.LeftClickItem or MacroAction.RightClickItem);

    // The inventory steps wait until the screen shows they have happened, so they need no pause of their own
    // when nothing follows, or when what follows looks for its card itself.
    private static bool SeenToBeDone(List<MacroStep> steps, int index) => steps[index].Action switch
    {
        MacroAction.OpenInventory => index + 1 == steps.Count
            || steps[index + 1].Action is MacroAction.LeftClickItem or MacroAction.RightClickItem,
        MacroAction.CloseInventory => index + 1 == steps.Count,
        _ => false,
    };

    private void Check(CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if (!game.CanRun) throw new Failed("the game is not in front any more.");
    }

    // The inventory key switches it, so only press it when the inventory is not already as wanted.
    private async Task SetInventoryAsync(bool open, CancellationToken stop)
    {
        if (game.InventoryOpen == open) return;
        // Watched from the moment the key goes down, not only once it is up again.
        var press = input.PressKeyAsync(InventoryKey, HoldMs);
        try
        {
            if (!await WaitForAsync(() => game.InventoryOpen == open, stop))
                throw new Failed($"the inventory did not {(open ? "open" : "close")}. Check the inventory key.");
        }
        finally
        {
            await press;
        }
    }

    /// <returns>True when Shiftlock had to be switched off.</returns>
    private async Task<bool> ClickItemAsync(string name, bool right, CancellationToken stop)
    {
        if (!await WaitForAsync(() => game.FindItem(name) is not null, stop))
            throw new Failed(game.InventoryOpen ? $"\"{name}\" is not in the inventory." : "the inventory is not open.");

        var card = game.FindItem(name) ?? throw new Failed($"\"{name}\" went out of sight.");
        return await ClickAtAsync(card, right, stop, name);
    }

    // Moving the mouse only turns the camera while the game holds it, so Shiftlock is on for the turn. The right
    // button would turn it too, but the game takes that as an attack.
    private async Task TurnAsync(int distance, CancellationToken stop)
    {
        var pause = Math.Max(StepDelayMs, SettleMs);
        var switched = false;
        try
        {
            if (!await LockedAsync(stop))
            {
                Check(stop);
                await input.PressKeyAsync(ShiftLockKey, HoldMs);
                switched = true;
                await PauseAsync(pause, stop);
                if (!await LockedAsync(stop)) throw new Failed("Shiftlock did not switch on. Check the Shiftlock key.");
            }
            Check(stop);
            input.MoveBy(distance);
            await input.Sent();
            await PauseAsync(pause, stop);
        }
        finally
        {
            if (switched && game.CanRun) await input.PressKeyAsync(ShiftLockKey, HoldMs);
        }
    }

    /// <summary>Puts the mouse beside the middle and sees whether the game pulls it back.</summary>
    private async Task<bool> LockedAsync(CancellationToken stop)
    {
        var area = game.Area;
        var beside = new Point(area.X + area.Width / 2 + area.Height / 5, area.Y + area.Height / 2);
        input.MoveTo(beside);
        await input.Sent();
        await PauseAsync(LockLookMs, stop, () => PulledToMiddle(beside));
        return PulledToMiddle(beside);
    }

    /// <summary>
    /// The menu keys alone, for the day farm, which presses them in the menu too, where there is no hotbar.
    /// </summary>
    /// <returns>False when another macro is running or Roblox stopped being in front.</returns>
    public async Task<bool> PressMenuAsync(Func<bool> inFront, CancellationToken stop)
    {
        if (Running || !inFront()) return false;
        using var own = _stop = CancellationTokenSource.CreateLinkedTokenSource(stop);
        try
        {
            await MenuAsync(inFront, inFront, own.Token);
            return true;
        }
        catch (Failed)
        {
            return false;
        }
        finally
        {
            _stop = null;
        }
    }

    // The game's menu button is reached with Roblox's UI navigation, not the mouse: switching it on selects the
    // button, Enter presses it, and it is switched off again.
    private async Task MenuAsync(Func<bool> mayPress, Func<bool> inFront, CancellationToken stop)
    {
        await input.PressKeyAsync(UiKey, HoldMs);
        try
        {
            await PauseAsync(UiPauseMs, stop);
            stop.ThrowIfCancellationRequested();
            if (!mayPress()) throw new Failed("the game is not in front any more.");
            await input.PressKeyAsync(new MacroKey(MacroKeys.Enter, false), HoldMs);
            await PauseAsync(UiPauseMs, stop);
        }
        finally
        {
            // Off again also when stopped halfway, but never sent to another window.
            if (inFront()) await input.PressKeyAsync(UiKey, HoldMs);
        }
    }

    private static Point Middle(Int32Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    /// <param name="item">The card meant, which is looked at once more before the click.</param>
    /// <returns>True when Shiftlock had to be switched off.</returns>
    private async Task<bool> ClickAtAsync(Int32Rect place, bool right, CancellationToken stop, string? item = null)
    {
        var target = Middle(place);
        input.MoveTo(target);
        await input.Sent();
        var look = game.InventoryLooks;
        var settle = Math.Min(StepDelayMs, SettleMs);
        await PauseAsync(settle, stop, () => PulledToMiddle(target));

        // With Shiftlock on, the game pulls the mouse straight back to the middle.
        var unlocked = false;
        if (PulledToMiddle(target))
        {
            Check(stop);
            await input.PressKeyAsync(ShiftLockKey, HoldMs);
            unlocked = true;
            await PauseAsync(StepDelayMs, stop);
            input.MoveTo(target);
            await input.Sent();
            look = game.InventoryLooks;
            await PauseAsync(settle, stop);
        }

        if (item is not null) await ConfirmAsync(item, place, look, stop);
        Check(stop);
        await input.ClickAsync(right, HoldMs);
        return unlocked;
    }

    /// <summary>
    /// Makes sure, in a picture taken since the mouse got there, that the card is still under it. Cards move
    /// while the inventory is opening or being sorted: then the mouse follows, until one stays put.
    /// </summary>
    private async Task ConfirmAsync(string name, Int32Rect place, int look, CancellationToken stop)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        var target = Middle(place);
        var slack = Math.Max(3, place.Width / 10);
        while (true)
        {
            Check(stop);
            if (game.InventoryLooks != look)
            {
                look = game.InventoryLooks;
                if (game.FindItem(name) is { } now && (Middle(now) - target).Length > slack)
                {
                    target = Middle(now);
                    input.MoveTo(target);
                    await input.Sent();
                    await PauseAsync(Math.Min(StepDelayMs, SettleMs), stop);
                    look = game.InventoryLooks;
                    continue;
                }
                // A card under the mouse lights up, and may not have been read again yet.
                if (game.CardAt(target)) return;
            }
            if (waited.ElapsedMilliseconds > PatienceMs) throw new Failed($"\"{name}\" went out of sight.");
            await PauseAsync(PollMs, stop);
        }
    }

    /// <summary>Waits accurately, or until <paramref name="until"/> says there is no need to.</summary>
    private static async Task PauseAsync(int milliseconds, CancellationToken stop, Func<bool>? until = null)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (waited.ElapsedMilliseconds < milliseconds && until?.Invoke() != true)
        {
            await PreciseDelay.For(until is null ? milliseconds - (int)waited.ElapsedMilliseconds : PollMs);
            stop.ThrowIfCancellationRequested();
        }
    }

    private bool PulledToMiddle(Point target)
    {
        var area = game.Area;
        var middle = new Point(area.X + area.Width / 2, area.Y + area.Height / 2);
        var now = input.Cursor;
        return (now - target).Length > 8 && (now - middle).Length <= Math.Max(24, area.Height / 27);
    }

    private async Task<bool> WaitForAsync(Func<bool> condition, CancellationToken stop)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            Check(stop);
            if (waited.ElapsedMilliseconds > PatienceMs) return false;
            await PauseAsync(PollMs, stop);
        }
        return true;
    }
}
