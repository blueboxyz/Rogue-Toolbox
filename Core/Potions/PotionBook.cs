using System.Collections.Concurrent;
using System.IO;
using System.Text.RegularExpressions;

namespace RogueToolbox;

/// <summary>A potion and what goes in it, one entry per click on the water, in the order added.</summary>
public record PotionRecipe(string Name, IReadOnlyList<string> Ingredients);

/// <summary>
/// Reads recipes written one to a line: "Name: Ingredient, 2 Other Ingredient, Third x3".
/// Nothing is guessed: a line that can't be read is named instead.
/// </summary>
public static class PotionBook
{
    private const int MostOfOne = 20;

    private static readonly ConcurrentDictionary<string, List<PotionRecipe>> Shipped = new();

    /// <summary>The potions that come with the app, from Data/potions.txt.</summary>
    public static IReadOnlyList<PotionRecipe> BuiltIn => From(CraftKind.Potions);

    /// <summary>The recipes that come with the app for this kind of making.</summary>
    public static IReadOnlyList<PotionRecipe> From(CraftKind kind) => Shipped.GetOrAdd(kind.Recipes, file =>
    {
        using var stream = typeof(PotionBook).Assembly.GetManifestResourceStream(file)!;
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd()).Recipes;
    });

    /// <summary>The built-in recipes and your own, by name. One of yours replaces a built-in one of the same name.</summary>
    public static List<PotionRecipe> With(IReadOnlyList<PotionRecipe> own, CraftKind? kind = null) =>
    [
        .. From(kind ?? CraftKind.Potions).Where(b => !own.Any(o => o.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase))).Concat(own)
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase),
    ];

    public static (List<PotionRecipe> Recipes, string? Problem) Parse(string text)
    {
        var recipes = new List<PotionRecipe>();
        string? problem = null;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0) continue;
            if (Read(line) is not { } recipe) problem ??= $"Line {i + 1} can't be read. Write it as  Name: Ingredient, Ingredient";
            else if (recipes.Any(r => r.Name.Equals(recipe.Name, StringComparison.OrdinalIgnoreCase)))
                problem ??= $"Line {i + 1}: \"{recipe.Name}\" is already above.";
            else recipes.Add(recipe);
        }
        return (recipes, problem);
    }

    private static PotionRecipe? Read(string line)
    {
        var colon = line.IndexOf(':');
        if (colon <= 0) return null;
        var name = line[..colon].Trim();
        var ingredients = new List<string>();
        foreach (var part in line[(colon + 1)..].Split(','))
        {
            // "2 Scroom", "2x Scroom" or "Scroom x2".
            var match = Regex.Match(part.Trim(), @"^(?:(\d+)\s*[x×]?\s+)?(.*?)(?:\s+[x×]\s*(\d+))?$");
            var item = match.Groups[2].Value.Trim();
            var number = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[3].Value;
            var count = 1;
            if (!item.Any(char.IsLetter) || (number.Length > 0 && !int.TryParse(number, out count))
                || count is < 1 or > MostOfOne) return null;
            for (var i = 0; i < count; i++) ingredients.Add(item);
        }
        return name.Length > 0 && ingredients.Count > 0 ? new PotionRecipe(name, ingredients) : null;
    }
}
