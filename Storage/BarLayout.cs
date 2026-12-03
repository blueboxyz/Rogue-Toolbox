namespace RogueToolbox;

/// <summary>Where the slots are, relative to the bottom centre of the game window.</summary>
public class BarLayout
{
    // At 1920x1080 slot 1 is at x=537, y=1014: this far left of centre and above the bottom.
    public const int DefaultLeftOfCentre = 423, DefaultAboveBottom = 66;

    public int OffsetX { get; set; }
    public int OffsetY { get; set; }
    public int Width { get; set; } = 54;
    public int Height { get; set; } = 53;
    public double Pitch { get; set; } = 72;
}
