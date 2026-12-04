namespace RogueToolbox;

/// <summary>
/// What happens to an error nothing else caught: the app lets go of every key and button it is holding, writes
/// the error down, and carries on, unless the errors keep coming.
/// </summary>
/// <param name="log">Writes one problem down.</param>
/// <param name="release">Lets go of everything the app is holding down.</param>
/// <param name="now">A clock, for counting errors that come close together.</param>
public sealed class CrashGuard(Action<string> log, Action release, Func<TimeSpan> now)
{
    /// <summary>This many errors within <see cref="Window"/> close the app rather than repeat forever.</summary>
    public const int MostTogether = 5;
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly Queue<TimeSpan> _recent = new();
    private readonly object _lock = new();

    /// <param name="where">Which part it came from, for the log.</param>
    /// <param name="fatal">The app ends whatever is done.</param>
    /// <returns>True when the app may carry on.</returns>
    public bool Handle(Exception error, string where, bool fatal)
    {
        // Each step on its own: a failure in one must not stop the others.
        try { release(); }
        catch (Exception ex) { Try(() => log($"letting go of keys failed: {ex.Message}")); }
        Try(() => log($"{where}: {error}"));
        if (fatal) return false;
        lock (_lock)
        {
            var at = now();
            _recent.Enqueue(at);
            while (at - _recent.Peek() > Window) _recent.Dequeue();
            return _recent.Count < MostTogether;
        }
    }

    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception) { }   // nowhere left to report it
    }
}
