namespace RogueToolbox;

/// <summary>A move in a user's profile. Blank values mean "use the database".</summary>
public class Move
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";

    /// <summary>The user's own left-click (M1) cooldown in seconds.</summary>
    public double? Cooldown { get; set; }

    /// <summary>The user's own right-click cooldown in seconds: M2, or the snap cooldown for spells.</summary>
    public double? Cooldown2 { get; set; }
}

public class Profile
{
    public const int SlotCount = 12;

    public string Name { get; set; } = "Default";
    public List<Move> Moves { get; set; } = [];

    /// <summary>Move id per hotbar slot, in the order 1 2 3 4 5 6 7 8 9 0 - =</summary>
    public string?[] Slots { get; set; } = new string?[SlotCount];

    /// <summary>Race and class switches you have set, by <see cref="Trait"/> id.</summary>
    public Dictionary<string, bool> Switches { get; set; } = [];

    public Move? MoveInSlot(int slot) => Moves.Find(m => m.Id == Slots[slot]);

    public override string ToString() => Name;
}
