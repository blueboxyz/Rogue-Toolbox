namespace RogueToolbox;

/// <summary>The hotbar and inventory on screen, and the presses and clicks that use them.</summary>
internal sealed class LivePotionPack(HotbarScanService scanner, InventoryWatcher inventory, MacroRunner runner,
    InputSender sender, MacroStore store, Func<bool> canAct) : IPotionPack
{
    public bool Ready => canAct() && scanner.Slots.Count > 0;

    public IReadOnlyDictionary<int, string> Hotbar => scanner.Texts;

    public (bool Known, int? Slot) InHand => (scanner.Equipped.Known, scanner.Equipped.Slot);

    public async Task<bool> PressSlotAsync(int slot, CancellationToken stop)
    {
        if (!canAct()) return false;
        await sender.PressKeyAsync(new MacroKey(MacroKeys.Slot(SlotList.KeyNames[slot])!.Value, false), 25);
        return true;
    }

    public IReadOnlyList<(string Name, bool Selected)> Cards => [.. inventory.Cards.Select(c => (c.Name, c.Selected))];

    public Task<bool> OpenInventoryAsync() => RunAsync(MacroAction.OpenInventory);

    public Task<bool> CloseInventoryAsync() => RunAsync(MacroAction.CloseInventory);

    public Task<bool> ClickCardAsync(string name) => RunAsync(MacroAction.LeftClickItem, name);

    private async Task<bool> RunAsync(MacroAction action, string value = "")
    {
        runner.InventoryKey = store.InventoryKey;
        runner.ShiftLockKey = store.ShiftLockKey;
        runner.StepDelayMs = store.StepDelayMs;
        inventory.Hurry = true;
        try
        {
            var step = new MacroStep { Action = action, Value = value };
            return await runner.RunAsync(new Macro { Name = "Potion", Steps = [step] }) == "Potion: done.";
        }
        finally
        {
            inventory.Hurry = false;
        }
    }
}
