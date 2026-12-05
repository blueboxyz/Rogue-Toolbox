namespace RogueToolbox;

/// <summary>
/// Brews one recipe a number of times: you show it the water and the stirring stick, then each potion is its
/// ingredients clicked into the water in order, followed by the stick, with empty hands.
/// </summary>
public class PotionMaker(IPotionGame game, Func<int, CancellationToken, Task> delay, CraftKind? kind = null)
{
    private readonly CraftKind _kind = kind ?? CraftKind.Potions;
    private const int BetweenClicksMs = 500;   // so that a double click doesn't show both places at once
    private const int SameSpotPixels = 12;
    private const string Still = "Keep your camera still  ·  Escape stops";

    /// <summary>The wait after each ingredient, and after stirring, for the game to take it.</summary>
    public int PauseMs { get; set; } = 60;

    /// <summary>Potions stirred so far.</summary>
    public int Made { get; private set; }

    /// <returns>Null when all were made, otherwise why not.</returns>
    public async Task<string?> RunAsync(PotionRecipe recipe, int amount, CancellationToken stop)
    {
        Made = 0;
        game.Show(new PotionPrompt("Keep your camera still", $"Click {_kind.Into}",
            "Empty hands, Shiftlock off  ·  Escape stops"));
        var water = await game.PickAsync(stop);
        await delay(BetweenClicksMs, stop);
        game.Show(new PotionPrompt("Keep your camera still", $"Now click {_kind.Then}", "Escape stops"));
        var stick = await game.PickAsync(stop);
        if (Math.Abs(water.X - stick.X) < SameSpotPixels && Math.Abs(water.Y - stick.Y) < SameSpotPixels)
            return "both clicks were in the same place. Is Shiftlock on?";
        await delay(PauseMs, stop);
        var count = recipe.Ingredients.Count;
        for (var potion = 1; potion <= amount; potion++)
        {
            var title = $"{recipe.Name}  {potion}/{amount}";
            for (var i = 0; i < count; i++)
            {
                stop.ThrowIfCancellationRequested();
                var ingredient = recipe.Ingredients[i];
                game.Show(new PotionPrompt(title, $"Adding {ingredient}  ({i + 1}/{count})", Still));
                if (await game.AddAsync(ingredient, water, stop) is { } why)
                    return i == 0 ? why : $"{why}. {_kind.PartDone}";
                await delay(PauseMs, stop);
            }
            game.Show(new PotionPrompt(title, _kind.Finishing, Still));
            if ((await game.PutAwayAsync(stop) ?? await game.StirAsync(stick, stop)) is { } problem)
                return $"{problem}. {_kind.Unfinished}";
            Made = potion;
            await delay(PauseMs, stop);
        }
        return null;
    }

}
