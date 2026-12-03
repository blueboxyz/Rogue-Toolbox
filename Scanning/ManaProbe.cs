namespace RogueToolbox;

/// <summary>
/// Looks at the mana bar about 30 times a second while mana dashes are on, so that a dash is judged by the mana
/// you had just before the key: the dash itself uses it up.
/// </summary>
internal sealed class ManaProbe(GameCapture capture, Func<ManaBar?> bar)
{
    private const double Needed = 3;   // percent
    private static readonly TimeSpan StillGood = TimeSpan.FromSeconds(0.25);

    private readonly FrameLimiter _looks = new(30);
    private bool _looking;
    private (TimeSpan At, bool Has)? _last;

    public bool HasMana(TimeSpan now) => _last is { Has: true } last && now - last.At <= StillGood;

    public async void Refresh(TimeSpan now)
    {
        if (_looking || !_looks.IsDue(now) || bar() is not { } found) return;
        _looking = true;
        try
        {
            var area = GameWindow.Area();
            var level = await Task.Run(() => capture.Capture(area, found.Inside) is { } image ? ManaLevelReader.Read(image) : (double?)null);
            if (level is { } percent) _last = (now, percent >= Needed);
        }
        catch (InvalidOperationException)
        {
            // Windows refused this capture; the next look will try again.
        }
        finally
        {
            _looking = false;
        }
    }
}
