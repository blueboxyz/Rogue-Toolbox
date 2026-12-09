namespace RogueToolbox;

/// <summary>One thing a macro does.</summary>
public enum MacroAction
{
    OpenInventory,
    CloseInventory,
    LeftClickItem,    // Value: the item's name
    RightClickItem,   // Value: the item's name
    PressSlot,        // Value: a hotbar key, 1 to =
    LeftClick,        // in the game, where the mouse was when the macro started
    RightClick,
    Wait,             // Value: milliseconds
    PressKey,         // Value: a letter, or Space, Tab, Shift, Ctrl, "," or "." (turn the camera)
    ClickMenu,        // the game's Menu button, by Roblox UI navigation (the name is in saved files)
    Turn180,          // turns the camera around. Value: how far the mouse is moved for that
}

public class MacroStep
{
    /// <summary>Half a turn at Roblox's mouse sensitivity 1, which moves half a degree for each step of the mouse.</summary>
    public const int UsualTurn = 360;

    public MacroAction Action { get; set; }
    public string Value { get; set; } = "";

    public bool NeedsValue => Action is MacroAction.LeftClickItem or MacroAction.RightClickItem
        or MacroAction.PressSlot or MacroAction.PressKey or MacroAction.Wait or MacroAction.Turn180;
}

/// <summary>A physical key: its scan code, so it means the same place on any keyboard layout.</summary>
public record struct MacroKey(int ScanCode, bool Extended)
{
    public readonly bool IsSet => ScanCode != 0;
}

/// <summary>Steps run once, in order, each time the key is pressed.</summary>
public class Macro
{
    public string Name { get; set; } = "New macro";
    public MacroKey Key { get; set; }
    public bool Enabled { get; set; } = true;
    public List<MacroStep> Steps { get; set; } = [];

    /// <summary>Keep the key from reaching the game while the macro can run, so that it only does the macro.</summary>
    public bool BlockKey { get; set; }

    /// <summary>
    /// No pauses of the app's own between steps: only the waits listed. Keys are held a little, clicks not at all,
    /// as an AutoHotkey script does it.
    /// </summary>
    public bool ExactTiming { get; set; }

    /// <summary>What is wrong with the steps, or null when they can all be run.</summary>
    public string? Problem()
    {
        if (Steps.Count == 0) return "It has no steps.";
        for (var i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            var value = step.Value.Trim();
            var wrong = step.Action switch
            {
                MacroAction.LeftClickItem or MacroAction.RightClickItem when value.Length == 0 => "needs an item name",
                MacroAction.PressSlot when MacroKeys.Slot(value) is null => "needs a hotbar key: 1 to 9, 0, - or =",
                MacroAction.PressKey when MacroKeys.Named(value) is null => "needs a letter, Space, Tab, Shift, Ctrl, comma or full stop",
                MacroAction.Wait when !int.TryParse(value, out var ms) || ms is < 0 or > 5000 => "needs 0 to 5000 milliseconds",
                MacroAction.Turn180 when !int.TryParse(value, out var far) || far is < 50 or > 5000 => "needs 50 to 5000",
                _ => null,
            };
            if (wrong is not null) return $"Step {i + 1} {wrong}.";
        }
        return null;
    }
}
