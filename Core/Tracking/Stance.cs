namespace RogueToolbox;

/// <summary>
/// A move you are "inside" (Rift Dive, Blade Crash, Withstand). A left click ends it, or it ends by
/// itself, and only then does its cooldown start.
/// </summary>
public record Stance(string MoveId, TimeSpan Started, MoveInfo Info, double Cooldown)
{
    public TimeSpan EndsByItself => Started + TimeSpan.FromSeconds(Info.StanceMax);

    /// <summary>A click in the first moments does not end it.</summary>
    public bool CanBeEnded(TimeSpan now) => now - Started >= TimeSpan.FromSeconds(Info.StanceLock);
}
