namespace RogueToolbox;

/// <summary>
/// Which inventory card a macro's item name means. Clicking the wrong item is worse than not finding it, and
/// many names are only a letter or two apart (Ice Charge, Fire Charge).
/// </summary>
public static class ItemMatcher
{
    /// <param name="cards">What was read on each card; Known when that matched a move. "" while unread.</param>
    /// <param name="knownName">The wanted name, spelled right, is a move the app knows.</param>
    /// <returns>The card's place in the list, or null.</returns>
    public static int? Find(string wanted, IReadOnlyList<(string Name, bool Known)> cards, bool knownName)
    {
        var name = MoveMatcher.Normalize(wanted);
        for (var i = 0; i < cards.Count; i++)
            if (MoveMatcher.Normalize(cards[i].Name) == name) return i;

        // Items the app doesn't know keep whatever was read, which may be a letter off. A card recognised as
        // another move is never taken for a move the app knows.
        var readings = new Dictionary<Move, int>();
        for (var i = 0; i < cards.Count; i++)
            if (cards[i].Name.Length > 0 && !(knownName && cards[i].Known))
                readings[new Move { Name = cards[i].Name }] = i;
        return MoveMatcher.Match(wanted, readings.Keys) is { } close ? readings[close] : null;
    }
}
