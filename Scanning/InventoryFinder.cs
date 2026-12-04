using System.Buffers;
using System.Windows;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>An item card. The equipped one is drawn larger.</summary>
public record FoundCard(Int32Rect Rect, bool Selected);

/// <summary>
/// Finds the item cards of an open inventory: separate parchment squares of one size above the hotbar.
/// Unlike hotbar slots they have no number tabs.
/// </summary>
public static class InventoryFinder
{
    /// <summary>The cards in the picture, row by row. Empty when no inventory is showing.</summary>
    public static List<FoundCard> Find(BitmapSource image)
    {
        using var picture = Picture.From(image);
        return Find(picture);
    }

    public static List<FoundCard> Find(Picture picture)
    {
        var parchment = ArrayPool<bool>.Shared.Rent(picture.Width * picture.Height);
        try
        {
            return Find(picture.Bytes, parchment, picture.Width, picture.Height);
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(parchment);
        }
    }

    private static List<FoundCard> Find(byte[] pixels, bool[] parchment, int width, int height)
    {
        var size = width * height;   // the borrowed memory may be longer
        for (var at = 0; at < size; at++)
        {
            var i = at * 4;
            int blue = pixels[i], green = pixels[i + 1], red = pixels[i + 2];
            // The same parchment as the hotbar, and the near white of a highlighted card.
            parchment[at] = red >= 185 && green >= 170 && blue >= 150 && red - blue is >= 4 and <= 52;
        }

        var squares = new List<Int32Rect>();
        var pending = new Stack<int>();
        for (var start = 0; start < size; start++)
        {
            if (!parchment[start]) continue;
            // Flood fill one connected patch, clearing it so it is only visited once.
            int left = int.MaxValue, right = 0, top = int.MaxValue, bottom = 0, count = 0;
            parchment[start] = false;
            pending.Push(start);
            while (pending.TryPop(out var at))
            {
                int x = at % width, y = at / width;
                (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
                count++;
                if (x > 0) Visit(at - 1);
                if (x < width - 1) Visit(at + 1);
                if (y > 0) Visit(at - width);
                if (y < height - 1) Visit(at + width);
            }

            int w = right - left + 1, h = bottom - top + 1;
            // A card is big, nearly square and mostly filled (its lettering leaves holes).
            if (w is >= 40 and <= 130 && h is >= 40 and <= 130 && Math.Abs(w - h) <= w / 6 && count >= w * h * 0.55)
                squares.Add(new Int32Rect(left, top, w, h));
        }

        void Visit(int index)
        {
            if (!parchment[index]) return;
            parchment[index] = false;
            pending.Push(index);
        }

        if (squares.Count < 2) return [];
        // Cards all share one size; anything else that happened to be square does not.
        var usual = squares.Select(s => s.Width).Order().ElementAt(squares.Count / 2);
        var slack = Math.Max(3, usual / 12);
        var cards = squares.Where(s => s.Width >= usual - slack && s.Width <= usual * 1.22).ToList();
        if (cards.Count < 2) return [];
        return cards.OrderBy(c => (c.Y + c.Height / 2) / usual).ThenBy(c => c.X)
            .Select(c => new FoundCard(c, c.Width > usual + slack)).ToList();
    }
}
