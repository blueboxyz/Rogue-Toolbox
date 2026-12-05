namespace RogueToolbox;

/// <summary>The potion maker's recipes and choices.</summary>
public class PotionSettings
{
    public const int MostPotions = 99, ShortestPause = 20, LongestPause = 3000;

    /// <summary>Your own recipes, beside the built-in ones. One potion to a line, as <see cref="PotionBook"/> reads them.</summary>
    public string Recipes { get; set; } = "";

    public string Chosen { get; set; } = "";
    public int Amount { get; set; } = 1;

    /// <summary>The wait after each ingredient and after stirring.</summary>
    public int ClickPauseMs { get; set; } = 60;
}
