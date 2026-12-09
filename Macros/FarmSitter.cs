using System.Diagnostics;
using System.Windows;

namespace RogueToolbox;

/// <summary>Takes a chair in hand, from the hotbar or else the inventory, and clicks in the game.</summary>
internal sealed class FarmSitter(HotbarScanService scanner, InventoryWatcher inventory, MacroRunner runner, InputSender sender,
    MacroStore store, Func<bool> canAct)
{
    private const int HotbarPatienceMs = 6000, InventoryPatienceMs = 4000;
    private const int EquipMs = 600;   // for the game to put it in hand
    private const int SeatedMs = 500;

    /// <summary>Empty the hand once sat down, so that no chair is held (a click on the NPC must not use it).</summary>
    public bool Unequip { get; set; }

    /// <summary>What it did and saw, for the log.</summary>
    public event Action<string>? Said;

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
        if (await ClickAsync(stop) is { } failed) return failed;
        return Unequip ? await PutAwayAsync(stop) : null;
    }

    // Double clicking any item in the inventory leaves nothing in the hand: the first click takes it, the second puts it away,
    // and whatever was held before is out of the hand either way.
    private async Task<string?> PutAwayAsync(CancellationToken stop)
    {
        await Task.Delay(SeatedMs, stop);
        if (!canAct()) return "the game is not in front to empty the hand";
        Said?.Invoke("Emptying the hand: double clicking an item in the inventory.");
        if (!await RunAsync(new MacroStep { Action = MacroAction.OpenInventory }))
            return "the inventory did not open to empty the hand";
        string? item = null;
        await WaitAsync(() => (item = inventory.Cards.FirstOrDefault(c => c.Name.Length > 0)?.Name) is not null, InventoryPatienceMs, stop);
        if (item is null)
        {
            await RunAsync(new MacroStep { Action = MacroAction.CloseInventory });
            return "no item in the inventory to double click";
        }
        var click = new MacroStep { Action = MacroAction.LeftClickItem, Value = item };
        var closed = await RunAsync(click, new MacroStep { Action = MacroAction.Wait, Value = "120" }, click,
            new MacroStep { Action = MacroAction.CloseInventory });
        return closed ? null : "the hand could not be emptied";
    }

    // The mouse is borrowed for the click and put back, as you may be using it elsewhere.
    private Task<string?> ClickAsync(CancellationToken stop)
    {
        var area = GameWindow.Area();
        return GameClick.AtAsync(sender, new Point(area.X + area.Width / 2, area.Y + area.Height * 45 / 100), canAct,
            exact: false, putBack: true, stop);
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
