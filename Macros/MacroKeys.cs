namespace RogueToolbox;

/// <summary>Which keys do what, by scan code.</summary>
public static class MacroKeys
{
    public const int Escape = 0x01, Enter = 0x1C, Backquote = 0x29, LeftShift = 0x2A, Backslash = 0x2B;

    // Mouse buttons can start macros too; they have no scan codes, so these stand in.
    public const int MiddleButton = -1, SideButton1 = -2, SideButton2 = -3;

    /// <summary>The names the "press key" step understands, with their scan codes.</summary>
    public static readonly IReadOnlyDictionary<string, int> NamedKeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["Q"] = 0x10, ["W"] = 0x11, ["E"] = 0x12, ["R"] = 0x13, ["T"] = 0x14, ["Y"] = 0x15, ["U"] = 0x16, ["I"] = 0x17,
        ["O"] = 0x18, ["P"] = 0x19, ["A"] = 0x1E, ["S"] = 0x1F, ["D"] = 0x20, ["F"] = 0x21, ["G"] = 0x22, ["H"] = 0x23,
        ["J"] = 0x24, ["K"] = 0x25, ["L"] = 0x26, ["Z"] = 0x2C, ["X"] = 0x2D, ["C"] = 0x2E, ["V"] = 0x2F, ["B"] = 0x30,
        ["N"] = 0x31, ["M"] = 0x32, ["Space"] = 0x39, ["Tab"] = 0x0F, ["Shift"] = LeftShift, ["Ctrl"] = 0x1D,
        // Roblox turns the camera 45 degrees with these: comma to the left, full stop to the right.
        [","] = 0x33, ["."] = 0x34,
    };

    /// <summary>Comma or full stop: Roblox turns the camera with them.</summary>
    public static bool TurnsCamera(int scanCode) => scanCode is 0x33 or 0x34;

    public static int? Named(string name) => NamedKeys.TryGetValue(name, out var code) ? code : null;
    private const int FirstSlot = 0x02;   // the number row, 1 to =
    private const string SlotNames = "1234567890-=";

    /// <summary>The scan code of the hotbar key with this label, or null when there is none.</summary>
    public static int? Slot(string label) =>
        label.Length == 1 && SlotNames.IndexOf(label[0]) is >= 0 and var index ? FirstSlot + index : null;

    /// <summary>Why a key can't start a macro, or null when it can. The game and this app use these already.</summary>
    public static string? WhyNotATrigger(MacroKey key, MacroKey inventory, MacroKey shiftLock)
    {
        if (key == inventory) return "That is the inventory key.";
        if (key == shiftLock) return "That is the Shiftlock key.";
        if (key.Extended) return null;
        return key.ScanCode switch
        {
            >= FirstSlot and < FirstSlot + 12 => "The number row is the hotbar.",
            0x11 or 0x1E or 0x1F or 0x20 or 0x39 => "That key moves your character.",
            0x1C or 0x35 => "That key is for chat.",
            0x3C or 0x3E => "Rogue Toolbox already uses that key.",   // F2, F4
            Escape => "Escape stops a macro.",
            _ => null,
        };
    }
}
