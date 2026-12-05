using System.Windows;

namespace RogueToolbox;

/// <summary>The game as it is on screen now, as far as macros care.</summary>
internal sealed class LiveMacroGame(Func<bool> canRun, InventoryWatcher inventory, MoveDatabase database) : IMacroGame
{
    private readonly HashSet<string> _known = [.. database.Names.Select(MoveMatcher.Normalize)];

    public bool CanRun => canRun();

    public bool InFront => GameWindow.IsFocused();

    public bool InventoryOpen => inventory.IsOpen;

    public Int32Rect Area => GameWindow.Area();

    public Int32Rect? FindItem(string name)
    {
        var cards = inventory.Cards;
        var found = ItemMatcher.Find(name, cards.Select(c => (c.Name, c.Move is not null)).ToList(),
            _known.Contains(MoveMatcher.Normalize(name)));
        return found is { } i ? OnScreen(cards[i].Rect, Area) : null;
    }

    public int InventoryLooks => inventory.Looks;

    public bool CardAt(Point screen)
    {
        var area = Area;
        return inventory.Cards.Select(c => OnScreen(c.Rect, area))
            .Any(r => screen.X >= r.X && screen.X < r.X + r.Width && screen.Y >= r.Y && screen.Y < r.Y + r.Height);
    }

    private static Int32Rect OnScreen(Int32Rect r, Int32Rect area) => new(r.X + area.X, r.Y + area.Y, r.Width, r.Height);
}
