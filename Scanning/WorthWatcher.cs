using System.Windows;

namespace RogueToolbox;

/// <summary>
/// Looks, now and then, at what can be sold: the stacks on the hotbar and on an open inventory's cards, and where
/// the silver counter is. The inventory's items are remembered after it is closed.
/// </summary>
internal class WorthWatcher(GameCapture capture, HotbarScanService scanner, InventoryWatcher inventory)
{
    private List<Holding> _hotbar = [], _inventory = [];

    /// <summary>Where the silver number ends, from the game's top left; null when it isn't on screen.</summary>
    public Point? Counter { get; private set; }

    public IReadOnlyList<Holding> Hotbar => _hotbar;
    public IReadOnlyList<Holding> Inventory => _inventory;

    public async Task LookAsync(PriceList prices)
    {
        var area = GameWindow.Area();
        var slots = scanner.Texts.Where(t => prices.Find(t.Value) is not null && scanner.Slots.ContainsKey(t.Key))
            .Select(t => (Name: t.Value, Rect: scanner.Slots[t.Key])).ToList();
        // An unread card would make the remembered list short, so only a fully read inventory replaces it.
        var cards = inventory.Cards.Any(c => c.Name.Length == 0) ? [] : inventory.Cards.ToList();

        var (counter, hotbar, carried) = await Task.Run(() =>
        {
            var top = Math.Max(0, Math.Min(area.Height - 60, slots.Count > 0 ? slots.Min(s => s.Rect.Y) - 4 : area.Height - 60));
            using var strip = capture.Capture(area, new Int32Rect(0, top, area.Width, area.Height - top));
            if (strip is null) return (default(Point?), default(List<Holding>), default(List<Holding>));
            var found = SilverCounterFinder.Find(strip) is { } at ? new Point(at.X, at.Y + top) : default(Point?);
            var held = slots.Select(s => new Holding(s.Name,
                StackCountReader.Read(strip, s.Rect with { Y = s.Rect.Y - top }) ?? 1)).ToList();
            return (found, held, Cards(area, cards.Where(c => prices.Find(c.Name) is not null).ToList()));
        });
        if (hotbar is null) return;
        (Counter, _hotbar) = (counter, hotbar);
        if (cards.Count > 0 && carried is not null) _inventory = carried;
    }

    // The cards, with room below the lowest for its tab.
    private List<Holding>? Cards(Int32Rect area, List<ItemCard> cards)
    {
        if (cards.Count == 0) return [];
        var top = Math.Max(0, cards.Min(c => c.Rect.Y));
        var bottom = Math.Min(area.Height, cards.Max(c => c.Rect.Y + c.Rect.Height) + 24);
        using var picture = capture.Capture(area, new Int32Rect(0, top, area.Width, bottom - top));
        return picture is null
            ? null
            : cards.Select(c => new Holding(c.Name,
                StackCountReader.Read(picture, c.Rect with { Y = c.Rect.Y - top }) ?? 1)).ToList();
    }
}
