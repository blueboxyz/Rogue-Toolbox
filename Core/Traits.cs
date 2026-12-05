namespace RogueToolbox;

/// <summary>
/// Something only one race or class has. Moves lists the moves whose timers it shows; one with no moves is
/// worked out from your keys or the screen instead.
/// </summary>
public record Trait(string Id, bool IsClass, string Group, string Label, bool OnByDefault, params string[] Moves)
{
    /// <summary>More about it, for those who want to know.</summary>
    public string Info { get; init; } = "";
}

/// <summary>Every race and class switch, following the Rogue Lineage Assist Tool's Race/Class pages.</summary>
public static class Traits
{
    public const string Fischeran = "fischeran", DzinDodges = "dzin-dodges", Whisperer = "whisperer", ManaDash = "mana-dash";

    // Timers of a move only start when you use it, so they are on. What is guessed or read from the screen is off.
    public static readonly IReadOnlyList<Trait> All =
    [
        new("awakened", false, "Dzin", "Awakened", true, "Awakened"),
        new(DzinDodges, false, "Dzin", "count Awakened's dodges", false)
            { Info = "Read from the screen. Ends the timer when they run out. Not checked in game." },
        new(Fischeran, false, "Fischeran", "dodge counter", false)
            { Info = "Read from the screen, with the 60 s regeneration. Not checked in game." },
        new("soul-rip", false, "Dinakeri", "Soul Rip", true, "Soul Rip") { Info = "Wraith Knights too: Soul Berserk." },
        new("vind", false, "Vind", "Tempest Soul", true, "Tempest Soul"),
        new("rigan", false, "Rigan", "Flood", true, "Flood"),
        new("construct", false, "Construct", "Galvanize", true, "Galvanize"),
        new("haseldan", false, "Haseldan", "Bloodline", true, "Bloodline"),
        new("scroom", false, "Metascroom / Scroom", "Decompose", true, "Decompose"),
        new("desendra", false, "Desendra", "Ink Blot", true, "Ink Blot"),
        new(Whisperer, true, "Whisperer", "double jump", false) { Info = "Space twice." },
        new("cadence", true, "Cadence", "songs", true,
            "Symphony of Horses", "Sweet Soothing", "Vinifera's Song", "Song of Lethargy", "Joyous Dance"),
        new("lapidarist", true, "Lapidarist", "shards", true, "Sapphire Shard", "Opal Shard", "Ruby Shard"),
        new(ManaDash, true, "Dragon Sage / Faceless", "mana dashes", false)
            { Info = "The five charges, read from the screen. Not checked in game." },
    ];

    public static bool IsOn(Profile profile, string id) =>
        profile.Switches.TryGetValue(id, out var on) ? on : All.First(t => t.Id == id).OnByDefault;

    /// <summary>False for a move whose race or class timer is switched off. It is still tracked.</summary>
    public static bool Shows(Profile profile, string move) =>
        All.FirstOrDefault(t => t.Moves.Contains(move, StringComparer.OrdinalIgnoreCase)) is not { } trait || IsOn(profile, trait.Id);
}
