namespace RogueToolbox;

/// <summary>The day farm's settings. Whether it is running is not saved: it never starts by itself.</summary>
public class FarmSettings
{
    public const int ShortestWait = 3, LongestWait = 120;

    public bool Chair { get; set; }

    /// <summary>Seconds in the menu before pressing Play.</summary>
    public int MenuWaitSeconds { get; set; } = 15;

    /// <summary>The countdown on screen, over any program.</summary>
    public bool ShowTimer { get; set; } = true;

    /// <summary>Where it was dragged to, in screen pixels; null for the top middle.</summary>
    public int? TimerX { get; set; }
    public int? TimerY { get; set; }

    /// <summary>A Discord webhook address, or empty for no alerts. Anyone who has it can post to the channel.</summary>
    public string Webhook { get; set; } = "";
}
