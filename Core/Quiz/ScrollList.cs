namespace RogueToolbox;

/// <summary>One of the scrolls the roulette can give, and how rare it is (4 is the rarest).</summary>
public sealed record Scroll(string Name, int Tier)
{
    public string TierName => Tier switch
    {
        4 => "Plane of Wind, tier 4",
        3 => "the Library's finest, tier 3",
        2 => "unique, tier 2",
        _ => "ordinary, tier 1",
    };
}

/// <summary>
/// The scrolls worth telling about, from the wiki's Scroll roulette tiers, and finding them among the names of the items in
/// the backpack ("Scroll of Telorum"). Names are read off the screen, so a letter or two out still counts.
/// </summary>
public static class ScrollList
{
    public static readonly IReadOnlyList<Scroll> All =
    [
        new("Snarvindur", 4), new("Percutiens", 4), new("Hoppa", 4),
        new("Fimbulvetr", 3), new("Manus Dei", 3), new("Ice Essence", 3), new("Sraunus", 3),
        new("Telorum", 2), new("Trahere", 2), new("Hystericus", 2), new("Contrarium", 2), new("Sagitta Sol", 2),
        new("Nocere", 1), new("Ignis", 1), new("Armis", 1), new("Celeritas", 1), new("Trickstus", 1),
        new("Scrupus", 1), new("Velo", 1), new("Viribus", 1),
    ];

    /// <summary>The listed scroll an item's name means, or null. Items that are not scrolls never match.</summary>
    public static Scroll? Match(string item)
    {
        var name = Normalize(item);
        if (!name.StartsWith("scroll")) return null;
        name = name.StartsWith("scrollof") ? name["scrollof".Length..] : name["scroll".Length..];
        if (name.Length == 0) return null;
        Scroll? best = null;
        var bestDistance = int.MaxValue;
        foreach (var scroll in All)
        {
            var wanted = Normalize(scroll.Name);
            var distance = Distance(name, wanted);
            // Short names allow one letter out, longer ones two.
            if (distance <= (wanted.Length >= 8 ? 2 : 1) && distance < bestDistance)
            {
                best = scroll;
                bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary>How many of each listed scroll the items include.</summary>
    public static Dictionary<Scroll, int> Count(IEnumerable<string> items)
    {
        var counts = new Dictionary<Scroll, int>();
        foreach (var item in items)
            if (Match(item) is { } scroll) counts[scroll] = counts.GetValueOrDefault(scroll) + 1;
        return counts;
    }

    /// <summary>The scrolls there are more of now than before.</summary>
    public static List<Scroll> Gained(IReadOnlyDictionary<Scroll, int> before, IReadOnlyDictionary<Scroll, int> after) =>
        [.. after.Where(a => a.Value > before.GetValueOrDefault(a.Key)).Select(a => a.Key)];

    private static string Normalize(string text) => new([.. text.Where(char.IsLetter).Select(char.ToLowerInvariant)]);

    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return row[b.Length];
    }
}
