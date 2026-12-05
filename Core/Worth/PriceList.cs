using System.Globalization;
using System.IO;

namespace RogueToolbox;

/// <summary>Your standing as a smith, which raises what forged weapons sell for.</summary>
public enum SmithRank { None, AdvancedSmith, Lapidarist }

/// <summary>What one of an item sells for.</summary>
public record Price(string Name, int Silver, bool Weapon = false);

/// <summary>
/// The sell prices: those in Data/prices.txt and your own, which replace them by name. A name read off the screen
/// has to be exact, or one letter off in a name of six or more: a wrong item would be money that isn't there.
/// </summary>
public class PriceList
{
    private readonly Dictionary<string, Price> _prices = [];

    public static double Bonus(SmithRank rank) => rank switch
    {
        SmithRank.AdvancedSmith => 1.166,
        SmithRank.Lapidarist => 1.33,
        _ => 1,
    };

    /// <param name="own">Your own lines, as in the file. Lines that can't be read are left out.</param>
    public PriceList(string own = "")
    {
        using var stream = typeof(PriceList).Assembly.GetManifestResourceStream("prices.txt")!;
        using var reader = new StreamReader(stream);
        Add(reader.ReadToEnd());
        Add(own);
    }

    /// <summary>The first line of your own that can't be read, or null.</summary>
    public static string? Problem(string own) => own.Split('\n').Select(line => line.Trim())
        .FirstOrDefault(line => line.Length > 0 && !line.StartsWith('#') && Read(line) is null);

    private void Add(string text)
    {
        var weapons = false;
        foreach (var line in text.Split('\n').Select(line => line.Trim()))
        {
            if (line == "[weapons]") weapons = true;
            if (line.StartsWith('#') || Read(line) is not var (name, silver)) continue;
            var key = MoveMatcher.Normalize(name);
            _prices[key] = new Price(name, silver, weapons || (_prices.TryGetValue(key, out var was) && was.Weapon));
        }
    }

    private static (string Name, int Silver)? Read(string line)
    {
        var colon = line.LastIndexOf(':');
        if (colon <= 0) return null;
        var name = line[..colon].Trim();
        return MoveMatcher.Normalize(name).Length > 0
               && int.TryParse(line[(colon + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var silver)
               && silver <= 100_000
            ? (name, silver)
            : null;
    }

    public Price? Find(string read)
    {
        var key = MoveMatcher.Normalize(read);
        if (key.Length == 0) return null;
        if (_prices.TryGetValue(key, out var exact)) return exact;
        // "Scroll of ..." is any scroll, unless it was given a price of its own above.
        if (key.StartsWith("scroll") && _prices.TryGetValue("scroll", out var scroll)) return scroll;
        var close = _prices.Where(p => p.Key.Length >= 6 && OneLetterOff(key, p.Key)).Select(p => p.Value).ToList();
        return close.Count == 1 ? close[0] : null;
    }

    private static bool OneLetterOff(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        var start = 0;
        while (start < a.Length && start < b.Length && a[start] == b[start]) start++;
        var end = 0;
        while (end < a.Length - start && end < b.Length - start && a[^(end + 1)] == b[^(end + 1)]) end++;
        return Math.Max(a.Length, b.Length) - start - end <= 1;
    }
}
