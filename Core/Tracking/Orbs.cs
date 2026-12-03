namespace RogueToolbox;

/// <summary>
/// Snap Tenebris: the first right click casts it, the orbs appear shortly after, and each further right
/// click sends one. The cooldown starts with the last.
/// </summary>
public record Orbs(string MoveId, TimeSpan CastAt, MoveInfo Info, double Cooldown)
{
    public int Sent { get; init; }

    public bool Ready(TimeSpan now) => now - CastAt >= TimeSpan.FromSeconds(Info.OrbDelay);
}
