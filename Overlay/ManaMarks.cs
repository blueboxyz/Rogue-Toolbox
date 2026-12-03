using System.Windows;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>
/// The overlay on the mana bar: a frame over the whole bar and the equipped spell's casting ranges inside it.
/// Everything inside stays see-through, so the game's own mana level shows.
/// </summary>
public static class ManaMarks
{
    private const int Border = 6;   // how far the frame reaches past the inside of the bar: it covers the rails

    private static readonly Color Normal = Color.FromArgb(185, 0x5F, 0xB4, 0xBE);
    private static readonly Color Snap = Color.FromArgb(195, 0x2C, 0x45, 0x96);

    /// <summary>The bar's size relative to usual: its inside is 30 pixels wide at the usual interface size.</summary>
    private static double ScaleOf(ManaBar bar) => Math.Abs(bar.Inside.Width - 30) <= 2 ? 1 : bar.Inside.Width / 30.0;

    private static int Px(ManaBar bar, int usual) => (int)Math.Round(usual * ScaleOf(bar));

    /// <summary>The area the overlay may draw in. Room is left above and below for the diamonds.</summary>
    public static Int32Rect Canvas(ManaBar bar) => Grow(bar.Inside, Px(bar, Border + 2), Px(bar, Border + 8));

    /// <summary>
    /// Both ranges use the whole width of the bar. Only where they overlap is it split: normal cast on the
    /// left, snap cast on the right.
    /// </summary>
    public static List<SlotBox> Build(ManaBar bar, MoveInfo? spell)
    {
        var normal = spell?.CastMana is { Length: 2 } n ? n : null;
        var snap = spell?.SnapMana is { Length: 2 } s ? s : null;
        if (normal is null && snap is null) return [];

        var scale = ScaleOf(bar);
        var boxes = new List<SlotBox> { new(Grow(bar.Inside, Px(bar, Border), Px(bar, Border)), "", BoxStyle.ManaFrame, Scale: scale) };

        // Cut the bar at every edge of either range, then fill each piece with whichever ranges cover it.
        var edges = (normal ?? []).Concat(snap ?? []).Distinct().Order().ToList();
        var pieces = new List<(double Low, double High, bool Normal, bool Snap)>();
        foreach (var (low, high) in edges.Zip(edges.Skip(1)))
        {
            var middle = (low + high) / 2;
            var piece = (low, high, Covers(normal, middle), Covers(snap, middle));
            if (piece.Item3 || piece.Item4) pieces.Add(piece);
        }

        var half = bar.Inside.Width / 2;
        foreach (var (low, high, isNormal, isSnap) in pieces)
        {
            var top = bar.YAt(high);
            var height = Math.Max(2, bar.YAt(low) - top);
            if (isNormal) Add(bar.Inside.X, isSnap ? half : bar.Inside.Width, "CAST", Normal);
            if (isSnap) Add(bar.Inside.X + (isNormal ? half : 0), isNormal ? bar.Inside.Width - half : bar.Inside.Width, "SNAP", Snap);

            void Add(int x, int width, string name, Color color)
            {
                // The name goes in once, where there is room for it.
                var named = width == bar.Inside.Width && height >= 13 * scale && boxes.All(b => b.Label != name);
                boxes.Add(new SlotBox(new Int32Rect(x, top, width, height), named ? name : "", BoxStyle.Mana, color, scale));
            }
        }
        return boxes;
    }

    private static bool Covers(double[]? range, double percent) => range is not null && percent > range[0] && percent < range[1];

    private static Int32Rect Grow(Int32Rect r, int x, int y) => new(r.X - x, r.Y - y, r.Width + 2 * x, r.Height + 2 * y);
}
