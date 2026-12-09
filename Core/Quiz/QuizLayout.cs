namespace RogueToolbox;

/// <summary>
/// Where the quiz screens are drawn, worked out for a window size. Every place below is written as it is at
/// 1920x1080 and scaled by the window's height. Things round the character are measured from the middle of the
/// window, the dialogue box from its bottom. Only 1920x1080 has been checked against real pictures.
/// </summary>
public readonly record struct QuizLayout(int Width, int Height)
{
    public const int NameRows = 5;

    // At 1080 high: the first name's middle, the gap between names, and the width of the band read for each.
    private const double FirstNameY = 579, NameGap = 24, NameBandHalfWidth = 60, NameBandHalfHeight = 9;
    private const double ButtonY = 906, LeftButtonX = 835, RightButtonX = 1085, ButtonHalfWidth = 113, ButtonHalfHeight = 11;

    public double Scale => Height / 1080.0;

    public double FromMiddleX(double reference) => Width / 2.0 + (reference - 960) * Scale;
    public double FromMiddleY(double reference) => Height / 2.0 + (reference - 540) * Scale;
    public double FromBottomY(double reference) => Height - (1080 - reference) * Scale;

    /// <summary>The middle of one of the five names, on screen.</summary>
    public (int X, int Y) Name(int row) => ((int)Math.Round(FromMiddleX(960)), (int)Math.Round(FromMiddleY(FirstNameY + NameGap * row)));

    /// <summary>The area read to find what a name says: its rectangle on screen.</summary>
    public (int Left, int Top, int Width, int Height) NameBand(int row)
    {
        var (x, y) = Name(row);
        var half = (int)Math.Round(NameBandHalfWidth * Scale);
        var high = (int)Math.Round(NameBandHalfHeight * Scale);
        return (x - half, y - high, half * 2, high * 2 + 1);
    }

    public (int X, int Y) LeftButton => ((int)Math.Round(FromMiddleX(LeftButtonX)), (int)Math.Round(FromBottomY(ButtonY)));
    public (int X, int Y) RightButton => ((int)Math.Round(FromMiddleX(RightButtonX)), (int)Math.Round(FromBottomY(ButtonY)));
    public (int X, int Y) CentreButton => ((int)Math.Round(FromMiddleX(960)), (int)Math.Round(FromBottomY(ButtonY)));

    /// <summary>A dialogue button's rectangle on screen, from the middle of the button.</summary>
    public (int Left, int Top, int Width, int Height) ButtonRect((int X, int Y) middle, double halfWidth = ButtonHalfWidth) =>
        (middle.X - (int)Math.Round(halfWidth * Scale), middle.Y - (int)Math.Round(ButtonHalfHeight * Scale),
         (int)Math.Round(halfWidth * 2 * Scale), (int)Math.Round(ButtonHalfHeight * 2 * Scale));

    /// <summary>Where the model floats: 400x290 at 1080, from above the head down to just over the first name.</summary>
    public (double Left, double Top) ModelOrigin => (FromMiddleX(760), FromMiddleY(230));

    /// <summary>Where the failure text is written, over the head.</summary>
    public (int Left, int Top, int Width, int Height) FailureText =>
        ((int)Math.Round(FromMiddleX(870)), (int)Math.Round(FromMiddleY(390)), (int)Math.Round(180 * Scale), (int)Math.Round(160 * Scale));
}
