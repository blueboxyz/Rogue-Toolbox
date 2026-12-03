namespace RogueHelper;

/// <summary>How the mana shield after a snap is raised.</summary>
public class ShieldSettings
{
    /// <summary>Raise the shield at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Tap G just before F, as Super Gaian's tool does.</summary>
    public bool TapG { get; set; } = true;

    /// <summary>From the snap to the shield, and how long F is then held.</summary>
    public int DelayMs { get; set; } = 150;
    public int HoldMs { get; set; } = 500;
}
