namespace RogueToolbox;

/// <summary>
/// Notices climbing the way Super Gaian's tool does: Space twice, then the mana falling slowly and steadily
/// (climbing takes about 6.5% a second; casting and sprinting take far more). It ends with Space, empty mana, or
/// when the mana stops falling like that. Times are in seconds. No Windows or UI code.
/// </summary>
public class ClimbDetector
{
    private const double Slowest = 3.5, Fastest = 10;   // % a second
    private const double Wobble = 2.5;                  // % a reading may be off a straight line
    private const double SuddenStep = 25;               // % a second in one step: that was a cast
    private const double Window = 0.6, DoubleSpace = 0.5, Confirm = 1.5, End = 2;

    private readonly List<(double At, double Mana)> _readings = [];
    private double _space = double.NegativeInfinity, _confirmUntil, _lastDrain;

    public bool Climbing { get; private set; }

    public void Space(double now)
    {
        if (Climbing)
        {
            Reset();
            return;
        }
        if (now - _space <= DoubleSpace)
        {
            // A double jump is also two spaces: only the mana draining makes it a climb.
            _space = double.NegativeInfinity;
            _confirmUntil = now + Confirm;
        }
        else _space = now;
    }

    /// <summary>The mana bar as read now, in percent, or null when it can't be read.</summary>
    public void Mana(double now, double? percent)
    {
        if (percent is not { } mana)
        {
            _readings.Clear();
        }
        else
        {
            _readings.Add((now, mana));
            _readings.RemoveAll(r => now - r.At > Window + 0.4);
        }

        var draining = Draining();
        if (draining) _lastDrain = now;
        if (!Climbing && draining && now <= _confirmUntil) Climbing = true;
        else if (Climbing && (percent is <= 1 || now - _lastDrain > End)) Reset();
    }

    public void Reset()
    {
        Climbing = false;
        _space = double.NegativeInfinity;
        _confirmUntil = 0;
        _readings.Clear();
    }

    // A straight line through the recent readings, falling at a climbing speed.
    private bool Draining()
    {
        if (_readings.Count < 3 || _readings[^1].At - _readings[0].At < Window * 0.8 || _readings[^1].Mana <= 1) return false;
        var time = _readings.Average(r => r.At);
        var mana = _readings.Average(r => r.Mana);
        var slope = _readings.Sum(r => (r.At - time) * (r.Mana - mana)) / _readings.Sum(r => (r.At - time) * (r.At - time));
        if (-slope is < Slowest or > Fastest) return false;
        if (_readings.Any(r => Math.Abs(r.Mana - (mana + slope * (r.At - time))) > Wobble)) return false;
        return _readings.Zip(_readings.Skip(1)).All(p => (p.First.Mana - p.Second.Mana) / Math.Max(0.25, p.Second.At - p.First.At) <= SuddenStep);
    }
}
