namespace RogueToolbox;

/// <summary>The quiz bot's settings. Whether it is running is not saved: it never starts by itself.</summary>
public class QuizSettings
{
    public const int FewestRounds = 0, MostRounds = 9999;

    /// <summary>How many times to pay (the left choice, 250 silver each, for a scroll) before stopping; 0 goes on until stopped.</summary>
    public int Rounds { get; set; }

    /// <summary>Also tell about the ordinary scrolls (tier 1), not only the rarer ones.</summary>
    public bool AlertOrdinary { get; set; } = true;

    /// <summary>A Discord webhook for the quiz's alerts; empty uses the day farm's. Anyone who has it can post to the channel.</summary>
    public string Webhook { get; set; } = "";

    /// <summary>Keep the pictures of right answers too. Wrong ones are always kept.</summary>
    public bool KeepCorrect { get; set; }
}
