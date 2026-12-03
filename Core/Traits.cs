namespace RogueToolbox;

/// <summary>
/// Something only one race or class has. Moves lists the moves whose timers it shows; one with no moves is
/// worked out from your keys or the screen instead.
/// </summary>
public record Trait(string Id, bool IsClass, string Group, string Label, bool OnByDefault, params string[] Moves);

/// <summary>Every race and class switch, following the Rogue Lineage Assist Tool's Race/Class pages.</summary>
public static class Traits
{
    public const string Fischeran = "fischeran", DzinDodges = "dzin-dodges", Whisperer = "whisperer", ManaDash = "mana-dash";

    // Timers of a move only start when you use it, so they are on. What is guessed or read from the screen is off.
    public static readonly IReadOnlyList<Trait> All =
    [
        new("awakened", false, "Dzin", "Awakened timer", true, "Awakened"),
        new(DzinDodges, false, "Dzin", "Count Awakened's dodges on screen (ends the timer when they run out)", false),
        new(Fischeran, false, "Fischeran", "Dodge counter, read from the screen, with the 60 s regeneration", false),
        new("soul-rip", false, "Dinakeri", "Soul Rip timer (Wraith Knights too: Soul Berserk)", true, "Soul Rip"),
        new("vind", false, "Vind", "Tempest Soul timer", true, "Tempest Soul"),
        new("rigan", false, "Rigan", "Flood timer", true, "Flood"),
        new("construct", false, "Construct", "Galvanize timer", true, "Galvanize"),
        new("haseldan", false, "Haseldan", "Bloodline timer", true, "Bloodline"),
        new("scroom", false, "Metascroom / Scroom", "Decompose timer", true, "Decompose"),
        new("desendra", false, "Desendra", "Ink Blot timer", true, "Ink Blot"),
        new(Whisperer, true, "Whisperer", "Double jump timer (Space twice)", false),
        new("cadence", true, "Cadence", "Song timers", true,
            "Symphony of Horses", "Sweet Soothing", "Vinifera's Song", "Song of Lethargy", "Joyous Dance"),
        new("lapidarist", true, "Lapidarist", "Shard timers", true, "Sapphire Shard", "Opal Shard", "Ruby Shard"),
        new(ManaDash, true, "Dragon Sage / Faceless", "Mana dashes: the five charges", false),
    ];

    public static bool IsOn(Profile profile, string id) =>
        profile.Switches.TryGetValue(id, out var on) ? on : All.First(t => t.Id == id).OnByDefault;

    /// <summary>False for a move whose race or class timer is switched off. It is still tracked.</summary>
    public static bool Shows(Profile profile, string move) =>
        All.FirstOrDefault(t => t.Moves.Contains(move, StringComparer.OrdinalIgnoreCase)) is not { } trait || IsOn(profile, trait.Id);
}
