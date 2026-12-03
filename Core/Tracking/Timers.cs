namespace RogueToolbox;

/// <summary>
/// Named countdowns. Before the cooldown proper, a countdown can have an "active" phase, and before that a
/// "startup" phase while the effect has not begun.
/// </summary>
public class Timers
{
    /// <summary>A click this close to the end of a cooldown already counts as ready.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(0.25);

    private readonly Dictionary<string, (TimeSpan Started, TimeSpan ActiveFrom, TimeSpan ActiveUntil, TimeSpan ReadyAt)> _timers = [];

    public void Start(string key, double cooldown, TimeSpan now, double lasts = 0, double startup = 0)
    {
        var activeFrom = now + TimeSpan.FromSeconds(startup);
        var activeUntil = activeFrom + TimeSpan.FromSeconds(lasts);
        _timers[key] = (now, activeFrom, activeUntil, activeUntil + TimeSpan.FromSeconds(cooldown));
    }

    /// <summary>Time until the effect begins.</summary>
    public TimeSpan Starting(string key, TimeSpan now) =>
        _timers.TryGetValue(key, out var t) && t.ActiveFrom > now ? t.ActiveFrom - now : TimeSpan.Zero;

    /// <summary>Time until the key is usable again.</summary>
    public TimeSpan Left(string key, TimeSpan now) =>
        _timers.TryGetValue(key, out var t) && t.ReadyAt > now ? t.ReadyAt - now : TimeSpan.Zero;

    /// <summary>True when a click now would do nothing because of this countdown.</summary>
    public bool IsBusy(string key, TimeSpan now) => Left(key, now) > Grace;

    /// <summary>Time the effect is still running.</summary>
    public TimeSpan Active(string key, TimeSpan now) =>
        _timers.TryGetValue(key, out var t) && t.ActiveUntil > now ? t.ActiveUntil - now : TimeSpan.Zero;

    /// <summary>
    /// How much of the current phase (startup, effect, cooldown) is still to go: 1 at its start, 0 at its end.
    /// </summary>
    public double Part(string key, TimeSpan now)
    {
        if (!_timers.TryGetValue(key, out var t) || t.ReadyAt <= now) return 0;
        var (from, to) = now < t.ActiveFrom ? (t.Started, t.ActiveFrom)
            : now < t.ActiveUntil ? (t.ActiveFrom, t.ActiveUntil)
            : (t.ActiveUntil, t.ReadyAt);
        return to > from ? Math.Clamp((to - now) / (to - from), 0, 1) : 0;
    }

    /// <summary>The effect is over early: its cooldown starts now, as long as it would have been.</summary>
    public void EndActive(string key, TimeSpan now)
    {
        if (!_timers.TryGetValue(key, out var t) || t.ActiveUntil <= now) return;
        _timers[key] = (t.Started, TimeSpan.FromTicks(Math.Min(t.ActiveFrom.Ticks, now.Ticks)), now, now + (t.ReadyAt - t.ActiveUntil));
    }

    public void Remove(string key) => _timers.Remove(key);

    public void Clear() => _timers.Clear();
}
