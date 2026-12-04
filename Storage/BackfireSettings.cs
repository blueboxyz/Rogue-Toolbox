namespace RogueToolbox;

/// <summary>Anti backfire: keeping spell casts from the game while the mana is outside their range.</summary>
public class BackfireSettings
{
    /// <summary>Off until you turn it on: it keeps clicks from the game.</summary>
    public bool Enabled { get; set; }

    /// <summary>Snap casts too (right click and R), not only normal casts (left click).</summary>
    public bool Snaps { get; set; } = true;
}
