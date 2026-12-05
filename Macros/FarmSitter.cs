using System.Diagnostics;
using System.Windows;

namespace RogueToolbox;

/// <summary>Takes a chair in hand, from the hotbar or else the inventory, and clicks in the game.</summary>
internal sealed class FarmSitter(HotbarScanService scanner, InventoryWatcher inventory, MacroRunner runner, InputSender sender,
    MacroStore store, Func<bool> canAct)
{
    private const int HotbarPatienceMs = 6000, InventoryPatienceMs = 4000;
    private const int EquipMs = 600;   // for the game to put it in hand

    /// <returns>Null when done, otherwise why not.</returns>
    public async Task<string?> SitAsync(CancellationToken stop)
    {
        // The hotbar has only just come back: wait for its slots to be read.
        if (!await WaitAsync(() => canAct() && scanner.Slots.Count > 0, HotbarPatienceMs, stop))
            return "the hotbar could not be read";
        await WaitAsync(() => ChairName.Slot(scanner.Texts) is not null, InventoryPatienceMs / 2, stop);

        if (ChairName.Slot(scanner.Texts) is { } slot)
        {
            // Only done right after joining, when nothing is in hand: one press takes it.
            if (!canAct()) return "the game is not in front";
            await sender.PressKeyAsync(new MacroKey(MacroKeys.Slot(SlotList.KeyNames[slot])!.Value, false), 40);
        }
        else if (await FromInventoryAsync(stop) is { } why) return why;

        await Task.Delay(EquipMs, stop);
        return await ClickAsync(stop);
    }

    // The mouse is borrowed for the click and put back, as you may be using it elsewhere.
    private async Task<string?> ClickAsync(CancellationToken stop)
    {
        if (!canAct()) return "the game is not in front";
        var was = sender.Cursor;
        var area = GameWindow.Area();
        sender.HoldMouse(true);
        try
        {
            sender.MoveTo(new Point(area.X + area.Width / 2, area.Y + area.Height * 45 / 100));
            await sender.Sent();
            await Task.Delay(100, stop);
            if (!canAct()) return "the game is not in front";
            if (!GameWindow.IsUnderMouse()) return "another window covers the game where it clicks";
            await sender.ClickAsync(false, 40);
            await Task.Delay(100, stop);
            return null;
        }
        finally
        {
            sender.MoveTo(was);
            await sender.Sent();
            sender.HoldMouse(false);
        }
    }

    private async Task<string?> FromInventoryAsync(CancellationToken stop)
    {
        if (!await RunAsync(new MacroStep { Action = MacroAction.OpenInventory }))
            return "no chair on the hotbar, and the inventory did not open";
        string? chair = null;
        await WaitAsync(() => (chair = inventory.Cards.FirstOrDefault(c => ChairName.Is(c.Name))?.Name) is not null,
            InventoryPatienceMs, stop);
        if (chair is null)
        {
            await RunAsync(new MacroStep { Action = MacroAction.CloseInventory });
            return "no chair on the hotbar or in the inventory";
        }
        return await RunAsync(new MacroStep { Action = MacroAction.LeftClickItem, Value = chair },
            new MacroStep { Action = MacroAction.CloseInventory })
            ? null
            : "the chair in the inventory could not be clicked";
    }

    private async Task<bool> RunAsync(params MacroStep[] steps)
    {
        runner.InventoryKey = store.InventoryKey;
        runner.ShiftLockKey = store.ShiftLockKey;
        runner.StepDelayMs = store.StepDelayMs;
        inventory.Hurry = true;
        try
        {
            return await runner.RunAsync(new Macro { Name = "Chair", Steps = [.. steps] }) == "Chair: done.";
        }
        finally
        {
            inventory.Hurry = false;
        }
    }

    private static async Task<bool> WaitAsync(Func<bool> until, int patience, CancellationToken stop)
    {
        var waited = Stopwatch.StartNew();
        while (!until())
        {
            if (waited.ElapsedMilliseconds > patience) return false;
            await Task.Delay(100, stop);
        }
        return true;
    }
}
