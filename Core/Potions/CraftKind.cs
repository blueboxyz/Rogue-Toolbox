namespace RogueToolbox;

/// <summary>
/// What is being made, in words: potions and forged weapons are made the same way. Ingredients are clicked into
/// one place and then a second place is clicked with empty hands.
/// </summary>
/// <param name="Recipes">The file of built-in recipes.</param>
/// <param name="Thing">What the list picks, as in "Potion".</param>
/// <param name="Into">The first place to click.</param>
/// <param name="Then">The second.</param>
/// <param name="LeavesHand">What is put in leaves the hand by itself (ore on an anvil), so nothing is put away.</param>
public record CraftKind(string Name, string Recipes, string Thing, string Into, string Then, string Finishing,
    string PartDone, string Unfinished, string About, bool LeavesHand = false)
{
    public static readonly CraftKind Potions = new("Potion maker", "potions.txt", "Potion",
        "the water in the cauldron", "the stirring stick", "Stirring",
        "The cauldron is part filled: empty it first", "The cauldron is filled but not stirred",
        "Stand at a cauldron and press Start. A banner over the game asks you to click the water and then the stirring stick. After that it takes each ingredient from the hotbar or inventory, puts it in, stirs, and repeats.");

    public static readonly CraftKind Smithing = new("Auto blacksmith", "smithing.txt", "Weapon",
        "the anvil", "the hammer", "Hammering",
        "The anvil is part loaded: clear it first", "The anvil is loaded but not hammered",
        "Stand at an anvil and press Start. A banner over the game asks you to click the anvil and then the hammer. After that it takes each bar from the hotbar or inventory, puts it on the anvil, hammers, and repeats.", LeavesHand: true);
}
