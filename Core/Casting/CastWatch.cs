namespace RogueToolbox;

/// <summary>
/// Whether a spell you cast may still be going on, so that the next click ends or cancels it instead of starting a
/// new cast: once a cast goes through, the next click always goes through too. Counted, not guessed from the mana
/// bar. It is over after that click, a hotbar key or a click on a hotbar slot, another spell in hand, or charging
/// again (the mana rising fast: a new cast is being got ready, so the last one must be done). No Windows or UI code.
/// </summary>
public sealed class CastWatch
{
    /// <summary>% a second: a rise at least this fast is charging (G adds about 60 % a second).</summary>
    public const double Rising = 25;

    /// <summary>A rise this soon after the cast is the bar catching up, not charging.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(300);

    private TimeSpan _castAt;
    private string? _spell;

    /// <summary>A cast may be going on: the next click ends or cancels it.</summary>
    public bool Going => _spell is not null;

    /// <summary>A cast of this spell went through to the game.</summary>
    public void Cast(string spell, TimeSpan now) => (_spell, _castAt) = (spell, now);

    /// <summary>The click that ended or cancelled it went through, a hotbar key was pressed, or it was switched off.</summary>
    public void End() => _spell = null;

    /// <summary>Called every frame: the spell now in hand, and the mana's speed in % a second (rising above 0).</summary>
    public void Update(TimeSpan now, string? inHand, double speed)
    {
        if (_spell is null) return;
        // Nothing known in hand is not taken as a change: the hotbar may just be hidden for a moment.
        var other = inHand is not null && !string.Equals(inHand, _spell, StringComparison.OrdinalIgnoreCase);
        if (other || (speed >= Rising && now - _castAt > Settle))
            _spell = null;
    }
}
