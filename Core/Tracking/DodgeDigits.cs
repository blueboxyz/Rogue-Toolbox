namespace RogueToolbox;

/// <summary>
/// Counts the game's "Dodges: x" down. The number is not read as text: a picture of it that is new, and stays,
/// is one dodge used. A picture seen before tells its own number.
/// </summary>
public class DodgeDigits(int total, int left)
{
    private const int LooksToBelieve = 3;
    private readonly Dictionary<int, bool[,]> _seen = [];
    private bool[,]? _now, _pending;
    private int _pendingLooks;

    public int Total { get; } = total;
    public int Left { get; private set; } = left;

    /// <summary>One look at the number. True when it counted a dodge.</summary>
    public bool Feed(bool[,] number)
    {
        if (_now is null)
        {
            _now = _seen[Left] = number;
            return false;
        }
        if (Same(number, _now))
        {
            (_pending, _pendingLooks) = (null, 0);
            return false;
        }
        _pendingLooks = _pending is not null && Same(number, _pending) ? _pendingLooks + 1 : 1;
        _pending = number;
        if (_pendingLooks < LooksToBelieve) return false;

        var known = _seen.Where(s => s.Key != Left && Same(number, s.Value)).Select(s => (int?)s.Key).FirstOrDefault();
        Left = Math.Clamp(known ?? Left - 1, 0, Total);
        _now = _seen[Left] = number;
        (_pending, _pendingLooks) = (null, 0);
        return true;
    }

    /// <summary>Do two small black and white pictures show the same digits?</summary>
    public static bool Same(bool[,] a, bool[,] b)
    {
        int both = 0, either = 0;
        for (var y = 0; y < Math.Min(a.GetLength(0), b.GetLength(0)); y++)
            for (var x = 0; x < Math.Min(a.GetLength(1), b.GetLength(1)); x++)
            {
                if (a[y, x] && b[y, x]) both++;
                if (a[y, x] || b[y, x]) either++;
            }
        return either == 0 || both >= either * 0.85;
    }
}
