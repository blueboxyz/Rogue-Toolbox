namespace RogueToolbox;

/// <summary>An item seen on the hotbar or in the inventory, and how many are stacked there.</summary>
public record Holding(string Name, int Count = 1);

/// <summary>One kind of item that can be sold, and what all of them fetch.</summary>
public record Appraised(string Name, int Count, int Silver);

/// <summary>What your things would sell for.</summary>
public static class Appraisal
{
    /// <summary>
    /// The inventory is only seen while open, so it is remembered. An item that is now on the hotbar is not
    /// counted from memory as well: the game keeps a stack in one place.
    /// </summary>
    public static List<Appraised> Of(IReadOnlyList<Holding> hotbar, IReadOnlyList<Holding> inventory,
        PriceList prices, SmithRank rank = SmithRank.None)
    {
        var onHotbar = hotbar.Select(h => prices.Find(h.Name)?.Name).OfType<string>().ToHashSet();
        return hotbar.Concat(inventory.Where(h => prices.Find(h.Name) is { } p && !onHotbar.Contains(p.Name)))
            .Select(held => (Price: prices.Find(held.Name), held.Count))
            .Where(held => held.Price is not null)
            .GroupBy(held => held.Price!)
            .Select(same =>
            {
                var count = same.Sum(held => held.Count);
                var each = same.Key.Silver * (same.Key.Weapon ? PriceList.Bonus(rank) : 1);
                return new Appraised(same.Key.Name, count, (int)Math.Floor(each * count));
            })
            .OrderByDescending(a => a.Silver).ThenBy(a => a.Name)
            .ToList();
    }
}
