namespace RogueToolbox;

/// <summary>
/// Looks at the mana bar about 60 times a second while mana dashes or anti backfire are on, so that a dash or a
/// cast is judged by the mana you had just before the key: the dash itself uses it up.
/// </summary>
internal sealed class ManaProbe(GameCapture capture, Func<ManaBar?> bar)
{
    private const double Needed = 3;   // percent
    private static readonly TimeSpan StillGood = TimeSpan.FromSeconds(0.25);

    private readonly FrameLimiter _looks = new(30);
    private bool _looking;
    private (TimeSpan At, double Level)? _last;

    /// <summary>Where the mana is heading, to judge it at the moment of a click rather than of the last picture.</summary>
    public ManaTrend Trend { get; } = new();

    public bool HasMana(TimeSpan now) => _last is { } last && last.Level >= Needed && now - last.At <= StillGood;

    /// <summary>The mana in percent from a picture taken at most <paramref name="age"/> ago, or null.</summary>
    public double? Level(TimeSpan now, TimeSpan age) => _last is { } last && now - last.At <= age ? last.Level : null;

    /// <summary>The last reading and its age, for the log.</summary>
    public string Describe(TimeSpan now) => _last is { } last
        ? $"last read {(now - last.At).TotalMilliseconds:0} ms ago: {last.Level:0} %"
        : "never read";

    public async void Refresh(TimeSpan now)
    {
        if (_looking || !_looks.IsDue(now) || bar() is not { } found) return;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            var level = await Task.Run(() =>
            {
                using var image = capture.Capture(area, found.Inside);
                return image is null ? (double?)null : ManaLevelReader.Read(image);
            });
            if (level is { } percent)
            {
                _last = (now, percent);
                Trend.Add(now, percent);
            }
        }
        catch (Exception ex)
        {
            // Windows refused this capture, or reading it failed: the next look tries again.
            DiagnosticLog.Problem($"ManaProbe: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _looking = false;
        }
    }
}
