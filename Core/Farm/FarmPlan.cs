namespace RogueToolbox;

/// <summary>What the day farm does next, for the timer on screen.</summary>
/// <param name="At">When, on the farm's clock in milliseconds; null while it is doing it.</param>
public record FarmPlan(string What, long? At = null)
{
    private const int SoonMs = 5000;

    /// <summary>Such as "Menu in 1:30", or just what it is doing.</summary>
    public string Text(long now)
    {
        if (At is not { } at) return What;
        var seconds = (Math.Max(0, at - now) + 999) / 1000;
        return $"{What} in {seconds / 60}:{seconds % 60:00}";
    }

    /// <summary>Roblox is about to be brought to the front, or is being used now.</summary>
    public bool Soon(long now) => At is not { } at || at - now <= SoonMs;
}
