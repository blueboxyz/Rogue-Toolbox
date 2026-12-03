namespace RogueToolbox;

/// <summary>
/// Turns readings of the processor time used so far into percentages of the whole PC (all cores together).
/// </summary>
public class CpuUsage(int processors)
{
    private TimeSpan _used, _elapsed, _gameUsed, _gameElapsed;
    private bool _wasInGame;

    /// <summary>Since the previous reading.</summary>
    public double Now { get; private set; }

    /// <summary>Since the app started.</summary>
    public double Average { get; private set; }

    /// <summary>Over the time the game was in front. Null until it has been.</summary>
    public double? InGame => _gameElapsed > TimeSpan.Zero ? Percent(_gameUsed, _gameElapsed) : null;

    /// <param name="used">Processor time used since the app started.</param>
    /// <param name="elapsed">Time passed since the app started.</param>
    public void Add(TimeSpan used, TimeSpan elapsed, bool inGame)
    {
        var passed = elapsed - _elapsed;
        if (passed <= TimeSpan.Zero) return;
        var spent = used - _used;
        Now = Percent(spent, passed);
        Average = Percent(used, elapsed);
        // Only whole stretches count: one where the game came or went is part something else.
        if (inGame && _wasInGame)
        {
            _gameUsed += spent;
            _gameElapsed += passed;
        }
        _used = used;
        _elapsed = elapsed;
        _wasInGame = inGame;
    }

    private double Percent(TimeSpan used, TimeSpan elapsed) => 100 * (used / elapsed) / processors;
}
