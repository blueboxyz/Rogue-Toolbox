namespace RogueToolbox;

/// <summary>Auto menu: one key that presses the game's Menu button.</summary>
public class MenuSettings
{
    public bool Enabled { get; set; }
    public MacroKey Key { get; set; }

    /// <summary>Keep the key from the game while it could run.</summary>
    public bool BlockKey { get; set; }

    public bool Opens(MacroKey key) => Key.IsSet && key == Key;

    /// <summary>What running it does, as the macro runner understands it.</summary>
    public Macro AsMacro() => new() { Name = "Auto menu", Steps = [new MacroStep { Action = MacroAction.ClickMenu }] };
}
