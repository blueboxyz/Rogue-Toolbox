namespace RogueToolbox;

/// <summary>How the mana shield after a snap is raised.</summary>
public class ShieldSettings
{
    /// <summary>Raise the shield at all. Off until you turn it on: it presses keys.</summary>
    public bool Enabled { get; set; }

    /// <summary>Tap G just before F, as Super Gaian's tool does.</summary>
    public bool TapG { get; set; } = true;

    /// <summary>From the snap to the shield, and how long F is then held.</summary>
    public int DelayMs { get; set; } = 50;
    public int HoldMs { get; set; } = 215;

    /// <summary>Settings saved with the first defaults, never changed by hand, move on to the current ones.</summary>
    public void Upgrade()
    {
        if ((DelayMs, HoldMs) != (150, 500)) return;
        var now = new ShieldSettings();
        (DelayMs, HoldMs) = (now.DelayMs, now.HoldMs);
    }
}
