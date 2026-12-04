namespace RogueToolbox;

/// <summary>What casts a spell: left click normal casts, right click and R snap cast.</summary>
public enum CastButton { Left, Right, RKey }

/// <summary>
/// Keeps a spell cast from the game while the mana bar is outside that spell's range, so it can't backfire.
/// Decides once per press: the release, and a key's repeats, go the same way as the press, so the game never
/// sees half of one.
/// </summary>
public sealed class AntiBackfire
{
    /// <summary>
    /// Percentage points of mana that a reading must be outside the range by. The picture is a frame or two old
    /// while the bar is charging, so a cast right at the edge is let through rather than wrongly kept.
    /// </summary>
    public const double Margin = 2;

    private readonly HashSet<CastButton> _kept = [], _passed = [];

    /// <summary>True when casting at this mana is outside the spell's range. False whenever anything is unknown.</summary>
    public static bool OutOfRange(MoveInfo? spell, bool snap, double? mana)
    {
        var range = snap ? spell?.SnapMana : spell?.CastMana;
        if (spell is not { Spell: true } || range is not [var low, var high] || mana is not { } level) return false;
        return level < low - Margin || level > high + Margin;
    }

    /// <summary>
    /// Judged by both the last picture of the bar and where its trend puts the mana now: only when both are outside
    /// the range. Right after G is let go of the trend overshoots for a moment, and before the next picture the
    /// picture lags behind; together they are only wrong when neither is.
    /// </summary>
    public static bool OutOfRange(MoveInfo? spell, bool snap, double? read, double? now) =>
        OutOfRange(spell, snap, read) && OutOfRange(spell, snap, now);

    /// <param name="wouldBackfire">Asked only when the press is new: should it be kept?</param>
    /// <returns>True to keep this press or release from the game.</returns>
    public bool Keep(CastButton button, bool down, Func<bool> wouldBackfire)
    {
        if (!down)
        {
            _passed.Remove(button);
            return _kept.Remove(button);
        }
        if (_kept.Contains(button)) return true;      // a key repeating while held
        if (_passed.Contains(button)) return false;
        if (wouldBackfire())
        {
            _kept.Add(button);
            return true;
        }
        _passed.Add(button);
        return false;
    }
}
