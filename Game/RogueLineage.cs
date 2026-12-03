namespace RogueToolbox;

/// <summary>
/// The places of the Rogue Lineage experience (universe 1087859240). It has no separate private server
/// place: a private server runs one of these.
/// </summary>
public static class RogueLineage
{
    public const long MainMenu = 3016661674, Gaia = 5208655184, Khei = 3541987450, ConquestLobby = 12687102410;

    /// <summary>ARCHIVED: the shared spell cast cooldown in Khei is switched off. Set to true to bring it back.</summary>
    public static bool KheiSpellCastCooldownEnabled { get; set; } = false;

    /// <summary>Seconds every spell waits after a normal cast in Khei. An estimate from play: adjust if off.</summary>
    public const double KheiSpellCastCooldown = 2;

    /// <summary>The places where cooldowns are tracked.</summary>
    public static bool IsPlayable(long place) => place is Gaia or Khei;

    public static string Describe(long place) => place switch
    {
        Gaia => "Rogue Lineage: Gaia",
        Khei => "Rogue Lineage: Khei",
        MainMenu => "Rogue Lineage main menu",
        ConquestLobby => "Conquest Lobby",
        _ => "another game",
    };
}
