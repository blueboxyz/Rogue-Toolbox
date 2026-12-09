namespace RogueToolbox;

/// <summary>The five creatures the quiz shows.</summary>
public enum CreatureKind { Arocknid, EvilEye, Golem, Howler, ZombieScroom }

public static class CreatureKinds
{
    public static string Title(this CreatureKind kind) => kind switch
    {
        CreatureKind.EvilEye => "Evil Eye",
        CreatureKind.ZombieScroom => "Zombie Scroom",
        _ => kind.ToString(),
    };

    public static IEnumerable<CreatureKind> All => Enum.GetValues<CreatureKind>();
}
