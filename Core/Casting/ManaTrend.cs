namespace RogueToolbox;

/// <summary>
/// Where the mana bar is heading, from its last readings. Charging (G) raises it about 60 % a second and letting go
/// drains it about 28 % a second, so a reading even 100 ms old can be several percent off by the time of a click:
/// <see cref="At"/> carries the latest reading forward along the trend. A straight line through the last
/// readings, so one misread picture can't throw it. No Windows or UI code.
/// </summary>
public sealed class ManaTrend
{
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(200);
    /// <summary>A trend is only carried this far past the last reading: the mana may turn (G let go of) any time.</summary>
    public static readonly TimeSpan Ahead = TimeSpan.FromMilliseconds(100);
    private const int FewestReadings = 3;

    private readonly List<(TimeSpan At, double Mana)> _readings = [];

    public void Add(TimeSpan now, double mana)
    {
        _readings.Add((now, mana));
        _readings.RemoveAll(r => now - r.At > Window);
    }

    /// <summary>The last reading.</summary>
    public (TimeSpan At, double Mana)? Last => _readings.Count > 0 ? _readings[^1] : null;

    /// <summary>% a second, rising above 0; 0 when there are too few readings to tell.</summary>
    public double Speed
    {
        get
        {
            if (_readings.Count < FewestReadings || _readings[^1].At - _readings[0].At < Window / 2) return 0;
            var time = _readings.Average(r => r.At.TotalSeconds);
            var mana = _readings.Average(r => r.Mana);
            var spread = _readings.Sum(r => Math.Pow(r.At.TotalSeconds - time, 2));
            return spread == 0 ? 0 : _readings.Sum(r => (r.At.TotalSeconds - time) * (r.Mana - mana)) / spread;
        }
    }

    /// <summary>The mana expected at <paramref name="time"/>: the last reading moved along the trend, at most <see cref="Ahead"/>.</summary>
    public double? At(TimeSpan time)
    {
        if (Last is not { } last) return null;
        var ahead = Math.Clamp((time - last.At).TotalSeconds, 0, Ahead.TotalSeconds);
        return Math.Clamp(last.Mana + Speed * ahead, 0, 100);
    }
}
