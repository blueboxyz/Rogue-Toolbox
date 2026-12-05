namespace RogueToolbox;

/// <summary>A day was gained. The number is null when the digits could not be read.</summary>
public record DayGain(int? Day);

/// <summary>
/// Notices the day counter going up. The digits are compared as pictures, so it works even when they can't be
/// read as a number. A new picture is only believed once it has stayed, which skips the counter turning over.
/// </summary>
public class DayTracker
{
    private const int LooksToBelieve = 3;
    private const double Alike = 0.85;

    private bool[][,]? _day, _pending;
    private (int, int) _size;
    private int _looks;

    /// <summary>The day on the counter, when it could be read.</summary>
    public int? Day { get; private set; }

    /// <summary>True once the counter has been seen well enough to notice it changing.</summary>
    public bool Watching => _day is not null;

    public async Task<DayGain?> FeedAsync(DaySight sight)
    {
        // At another window size, start over: the old picture says nothing about the new one.
        if (sight.Size != _size) (_size, _day, _pending, _looks) = (sight.Size, null, null, 0);
        if (_day is not null && Same(sight.Shape, _day))
        {
            (_pending, _looks) = (null, 0);
            return null;
        }
        _looks = _pending is not null && Same(sight.Shape, _pending) ? _looks + 1 : 1;
        _pending = sight.Shape;
        if (_looks < LooksToBelieve) return null;

        var first = _day is null;
        (_day, _pending, _looks) = (sight.Shape, null, 0);
        var before = Day;
        var now = await sight.Number();
        // The same or a lower number is not a new day: the picture changed for another reason.
        if (!first && now is { } n && before is { } b && n <= b) return null;
        Day = now ?? (first ? before : null);
        // After starting over, a higher number than before is still a new day.
        var gained = first ? now > before : true;
        return gained ? new DayGain(now) : null;
    }

    public static bool Same(bool[][,] a, bool[][,] b) =>
        a.Length == b.Length && a.Zip(b).All(pair => SameDigit(pair.First, pair.Second));

    private static bool SameDigit(bool[,] a, bool[,] b)
    {
        int both = 0, either = 0;
        for (var y = 0; y < Math.Min(a.GetLength(0), b.GetLength(0)); y++)
            for (var x = 0; x < Math.Min(a.GetLength(1), b.GetLength(1)); x++)
            {
                if (a[y, x] && b[y, x]) both++;
                if (a[y, x] || b[y, x]) either++;
            }
        return either == 0 || both >= either * Alike;
    }
}
