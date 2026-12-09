namespace RogueToolbox;

/// <summary>What the quiz bot needs to see and do. Places are pixels in the game window's own picture.</summary>
public interface IQuizGame
{
    /// <summary>Puts Roblox in front, so that clicks reach it. False when it can't be done.</summary>
    Task<bool> FocusAsync();

    /// <summary>Gives the front back to whatever <see cref="FocusAsync"/> took it from, if anything.</summary>
    Task ReleaseAsync();

    /// <summary>A picture of the whole game window. Null while there is none.</summary>
    Task<QuizFrame?> LookAsync();

    /// <summary>One left click. False when the game was not in front to take it, or something covered the place.</summary>
    Task<bool> ClickAsync(int x, int y, CancellationToken stop);

    /// <summary>Brings the camera as far out as it goes.</summary>
    Task ZoomOutAsync(CancellationToken stop);

    /// <summary>Turns the camera sideways, by dragging this many pixels (negative: the other way).</summary>
    Task TurnCameraAsync(int pixels, CancellationToken stop);

    /// <summary>The names of the items in the backpack, from the inventory, which it opens and closes. Null when it could not be read.</summary>
    Task<IReadOnlyList<string>?> ReadBackpackAsync(CancellationToken stop);
}

/// <summary>One answered quiz, for keeping: what was seen, what was guessed and what the game said.</summary>
/// <param name="Before">The picture from before the quiz came up, needed to cut the model out again later.</param>
public sealed record QuizAttempt(QuizFrame Quiz, QuizFrame Before, CreatureKind Guessed, double Clearness, CreatureKind[] Offered,
    int ChosenRow, bool Correct, DateTime At);

/// <summary>Where answered quizzes go to be kept. Failures are the valuable ones: they show what to learn.</summary>
public interface IQuizSink
{
    void Answered(QuizAttempt attempt);
}
