namespace RogueToolbox;

/// <summary>The hotbar and inventory as the potion maker uses them.</summary>
public interface IPotionPack
{
    /// <summary>The game is in front with its hotbar read.</summary>
    bool Ready { get; }

    /// <summary>The words on each hotbar slot.</summary>
    IReadOnlyDictionary<int, string> Hotbar { get; }

    /// <summary>The slot in hand: Known is false when the screen can't tell, Slot null for nothing.</summary>
    (bool Known, int? Slot) InHand { get; }

    /// <returns>False when it was not pressed.</returns>
    Task<bool> PressSlotAsync(int slot, CancellationToken stop);

    /// <summary>The inventory's cards as last read; empty while it is closed.</summary>
    IReadOnlyList<(string Name, bool Selected)> Cards { get; }

    Task<bool> OpenInventoryAsync();
    Task<bool> CloseInventoryAsync();
    Task<bool> ClickCardAsync(string name);
}
