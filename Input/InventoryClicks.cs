namespace RogueToolbox;

public enum InventoryClickResult
{
    /// <summary>Nothing to do with the inventory: treat as a normal click.</summary>
    Cast,
    /// <summary>A card was picked up: equip or unequip it.</summary>
    Equip,
    /// <summary>A click on the inventory that does nothing we track.</summary>
    Ignore,
}

/// <summary>What a click means while the inventory is open.</summary>
public static class InventoryClicks
{
    /// <summary>
    /// With Shiftlock on, the cursor is held in the middle of the screen, which the inventory covers. A right
    /// click there is still a cast (a snap, or M2), even when a card happens to be under it.
    /// </summary>
    public static InventoryClickResult Decide(bool onCard, bool inPanel, bool right, bool shiftLocked)
    {
        if (onCard && !right) return InventoryClickResult.Equip;
        if (shiftLocked) return InventoryClickResult.Cast;
        return onCard || inPanel ? InventoryClickResult.Ignore : InventoryClickResult.Cast;
    }
}
