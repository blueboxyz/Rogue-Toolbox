namespace RogueToolbox;

internal static class KeyNames
{
    /// <summary>What your keyboard calls the key.</summary>
    public static string Of(MacroKey key)
    {
        if (!key.IsSet) return "not set";
        switch (key.ScanCode)
        {
            case MacroKeys.MiddleButton: return "Middle mouse";
            case MacroKeys.SideButton1: return "Mouse back (XButton1)";
            case MacroKeys.SideButton2: return "Mouse forward (XButton2)";
        }
        var name = new char[64];
        var data = (key.ScanCode << 16) | (key.Extended ? 1 << 24 : 0);
        var length = Native.GetKeyNameText(data, name, name.Length);
        return length > 0 ? new string(name, 0, length) : $"key {key.ScanCode}";
    }
}
