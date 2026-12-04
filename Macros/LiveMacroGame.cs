using System.Windows;

namespace RogueToolbox;

/// <summary>The game as it is on screen now, as far as macros care.</summary>
internal sealed class LiveMacroGame(Func<bool> canRun, InventoryWatcher inventory, GameCapture capture, MoveDatabase database) : IMacroGame
{
    private readonly HashSet<string> _known = [.. database.Names.Select(MoveMatcher.Normalize)];

    public bool CanRun => canRun();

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

    public async Task<Int32Rect?> FindMenuButtonAsync()
    {
        var area = Area;
        var corner = MenuButtonFinder.Corner(area.Width, area.Height);
        var picture = await Task.Run(() =>
        {
            using var image = capture.Capture(area, corner);
            return image?.ToBitmap();   // read as text, which needs a WPF picture
        });
        if (picture is null || await MenuButtonFinder.FindAsync(picture) is not { } found) return null;
        return OnScreen(new Int32Rect(found.X + corner.X, found.Y + corner.Y, found.Width, found.Height), area);
    }

    private static Int32Rect OnScreen(Int32Rect r, Int32Rect area) => new(r.X + area.X, r.Y + area.Y, r.Width, r.Height);
}
