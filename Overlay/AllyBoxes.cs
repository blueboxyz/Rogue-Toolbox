using System.Windows;
using RogueToolbox.Sharing;

namespace RogueToolbox;

/// <summary>The others' health bars, stacked at the left of the game below Roblox's own buttons.</summary>
public static class AllyBoxes
{
    private const int Left = 16, Top = 90, Width = 210, Height = 34, Gap = 4, Most = 8;

    /// <summary>The window's place: the same however many there are, so it never has to be resized.</summary>
    public static Int32Rect Canvas(Int32Rect game, double scale) => new(
        game.X + Left, game.Y + Top,
        (int)(Width * scale), Rows(game, scale) * (int)((Height + Gap) * scale));

    // They must end above the middle of the game, where the mana bar starts.
    private static int Rows(Int32Rect game, double scale) =>
        Math.Clamp((int)((game.Height * 0.48 - Top) / ((Height + Gap) * scale)), 1, Most);

    public static List<SlotBox> Build(IReadOnlyList<SharedPlayer> others, Int32Rect game, double scale)
    {
        var canvas = Canvas(game, scale);
        return others.Take(Rows(game, scale)).Select((player, row) => new SlotBox(
            new Int32Rect(canvas.X, canvas.Y + row * (int)((Height + Gap) * scale), canvas.Width, (int)(Height * scale)),
            player.Hp is { } hp ? $"{player.Name}  {hp}%" : $"{player.Name}  ?",
            BoxStyle.Ally, Scale: scale, Part: (player.Hp ?? 0) / 100.0)).ToList();
    }
}
