namespace RogueToolbox;

/// <summary>A place on screen.</summary>
public readonly record struct Spot(int X, int Y);

/// <summary>What the banner over the game says.</summary>
public record PotionPrompt(string Title, string Text, string Note = "", bool Bad = false);

/// <summary>What the potion maker needs of the game.</summary>
public interface IPotionGame
{
    void Show(PotionPrompt prompt);

    /// <summary>Waits for your own click in the game and says where it was.</summary>
    Task<Spot> PickAsync(CancellationToken stop);

    /// <summary>Takes the ingredient freshly in hand and clicks the water with it once.</summary>
    /// <returns>Null when done, otherwise why not.</returns>
    Task<string?> AddAsync(string ingredient, Spot water, CancellationToken stop);

    /// <summary>Puts away what is in hand: the stirring stick can't be clicked while holding something.</summary>
    /// <returns>Null when done, otherwise why not.</returns>
    Task<string?> PutAwayAsync(CancellationToken stop);

    /// <returns>Null when done, otherwise why not.</returns>
    Task<string?> StirAsync(Spot stick, CancellationToken stop);
}
