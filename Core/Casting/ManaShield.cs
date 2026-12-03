namespace RogueToolbox;

/// <summary>Which snaps you want a mana shield right after.</summary>
public static class ManaShield
{
    private static readonly string[] Spells = ["Ignis", "Snarvindur"];

    public static bool After(MoveInfo? spell) => spell is not null && Spells.Contains(spell.Name, StringComparer.OrdinalIgnoreCase);
}
