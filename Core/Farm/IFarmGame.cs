namespace RogueToolbox;

/// <summary>The day counter as one look saw it.</summary>
/// <param name="Shape">Its digits as black and white pictures, to tell whether they changed.</param>
/// <param name="Size">Of the game window: at another size the digits are drawn differently.</param>
/// <param name="Number">Reads them as a number; null when that can't be done.</param>
public record DaySight(bool[][,] Shape, (int Width, int Height) Size, Func<Task<int?>> Number);

/// <summary>One look at the game. In game means the health bar is there; otherwise it is the menu.</summary>
public record FarmLook(bool InGame, DaySight? Day);

/// <summary>What the day farm needs to see and do.</summary>
public interface IFarmGame
{
    /// <summary>Puts Roblox in front, so that keys reach it. False when it can't be done.</summary>
    Task<bool> FocusAsync();

    /// <summary>Gives the front back to whatever <see cref="FocusAsync"/> took it from, if anything.</summary>
    Task ReleaseAsync();

    /// <summary>Null while there is no picture of the game.</summary>
    Task<FarmLook?> LookAsync();

    /// <summary>
    /// UI navigation on, Enter, off: presses the Menu button in game, and Play in the menu. False when Roblox
    /// was not in front to take it.
    /// </summary>
    Task<bool> PressMenuAsync(CancellationToken stop);

    /// <summary>Takes the chair in hand and clicks. Null when done, otherwise why not.</summary>
    Task<string?> SitAsync(CancellationToken stop);
}
