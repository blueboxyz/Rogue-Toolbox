using System.Windows;

namespace RogueToolbox;

/// <summary>
/// The silver counter in the game's bottom left corner: a grey coin and a white number. It sits the same number of
/// pixels from the corner whatever the window's size (seen at 100 % display scaling only).
/// </summary>
public static class SilverCounterFinder
{
    private const int CoinFromBottom = 21, CoinHalf = 7, DigitGap = 6, Widest = 140;

    /// <param name="picture">A picture whose left and bottom edges are the game's.</param>
    /// <returns>Where the number ends, at the middle of the coin's height; null when there is no silver counter.</returns>
    public static Point? Find(Picture picture)
    {
        var pixels = picture.Bytes;
        var middle = picture.Height - CoinFromBottom;
        if (middle - CoinHalf - 3 < 0 || picture.Width < Widest + 40) return null;

        (int Low, int High) At(int x, int y)
        {
            var i = (y * picture.Width + x) * 4;
            int b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
            return (Math.Min(b, Math.Min(g, r)), Math.Max(b, Math.Max(g, r)));
        }

        // The coin is plain grey all over; a gold one, or scenery, is not.
        double Grey(int cx, int cy)
        {
            var grey = 0;
            for (var y = cy - CoinHalf + 1; y < cy + CoinHalf; y++)
                for (var x = cx - CoinHalf + 1; x < cx + CoinHalf; x++)
                    if (At(x, y) is var (low, high) && high - low <= 28 && low >= 70 && high <= 235) grey++;
            var side = 2 * CoinHalf - 1;
            return grey / (double)(side * side);
        }

        var coin = (from x in Enumerable.Range(14, 22)
                    from y in Enumerable.Range(middle - 3, 7)
                    select (X: x, Y: y, Share: Grey(x, y))).MaxBy(c => c.Share);
        if (coin.Share < 0.85) return null;

        int? end = null;
        var gap = 0;
        for (var x = coin.X + CoinHalf + 4; x < Widest && gap <= (end is null ? 14 : DigitGap); x++)
        {
            var white = Enumerable.Range(coin.Y - 7, 15).Count(y => At(x, y).Low >= 215);
            if (white > 0) (end, gap) = (x + 1, 0);
            else gap++;
        }
        return end is { } last ? new Point(last, coin.Y) : null;
    }
}
