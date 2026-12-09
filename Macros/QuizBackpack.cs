using System.Diagnostics;

namespace RogueToolbox;

/// <summary>Opens the inventory and reads the names of the items in it, for the quiz bot to see which scrolls came.</summary>
internal sealed class QuizBackpack(InventoryWatcher inventory, MacroRunner runner, MacroStore store)
{
    private const int PatienceMs = 4000, SettleMs = 500;

    /// <returns>The names of the cards that could be read, or null when the inventory did not open or showed nothing.</returns>
    public async Task<IReadOnlyList<string>?> ReadAsync(CancellationToken stop)
    {
        runner.InventoryKey = store.InventoryKey;
        runner.ShiftLockKey = store.ShiftLockKey;
        runner.StepDelayMs = store.StepDelayMs;
        inventory.Hurry = true;
        try
        {
            if (!await RunAsync(MacroAction.OpenInventory)) return null;
            var waited = Stopwatch.StartNew();
            while (inventory.Cards.Count == 0 || inventory.Cards.Any(c => c.Name.Length == 0))
            {
                if (waited.ElapsedMilliseconds > PatienceMs) break;
                await Task.Delay(100, stop);
            }
            await Task.Delay(SettleMs, stop);   // for the last cards to be read
            var names = inventory.Cards.Select(c => c.Name).Where(n => n.Length > 0).ToList();
            await RunAsync(MacroAction.CloseInventory);
            return names.Count == 0 ? null : names;
        }
        finally
        {
            inventory.Hurry = false;
        }
    }

    private async Task<bool> RunAsync(MacroAction action) =>
        await runner.RunAsync(new Macro { Name = "Quiz", Steps = [new MacroStep { Action = action }] }) == "Quiz: done.";
}
