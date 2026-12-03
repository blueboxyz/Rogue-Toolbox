namespace RogueToolbox;

/// <summary>A race or class tag above the hotbar. Part is how much of its bar is left.</summary>
public record ClassTag(string Name, string Kind, TimeSpan Left, double Part);

// Race and class rules that go by keys or the screen rather than a hotbar slot. Values and behaviour follow the
// Rogue Lineage Assist Tool.
public partial class CooldownTracker
{
    private const double EnshroudJumpSeconds = 2.1;

    private const int ManaDashCount = 5;
    private const double ManaDashSeconds = 5.2;
    private static readonly TimeSpan ManaDashLock = TimeSpan.FromSeconds(0.2);
    private static readonly TimeSpan BothDashes = TimeSpan.FromSeconds(0.16), ChargeThenDash = TimeSpan.FromSeconds(0.5);

    private const int FischeranDodges = 5, AwakenedDodges = 10;
    private const double FischeranSeconds = 60;
    private static readonly TimeSpan TextGone = TimeSpan.FromSeconds(1.2), JustUsed = TimeSpan.FromSeconds(3);

    private readonly TimeSpan[] _manaDashes = new TimeSpan[ManaDashCount];   // when each is back
    private TimeSpan _manaLockedUntil;
    private TimeSpan? _chargedAt;

    private (DodgeDigits Digits, TimeSpan Started, TimeSpan ChangedAt)? _fischeran;
    private (DodgeDigits Digits, string Key, bool Seen)? _awakened;
    private TimeSpan? _textGoneSince;

    /// <summary>G was pressed: just before a dash it means a mana dash.</summary>
    public void ChargePressed(TimeSpan now) => _chargedAt = now;

    /// <summary>The dash key. For Dragon Sage and Faceless, with mana it takes one of the five mana dashes.</summary>
    /// <param name="hasMana">The mana bar had something in it just before.</param>
    public void Dash(Profile profile, TimeSpan now, bool backwards, bool hasMana)
    {
        if (!Traits.IsOn(profile, Traits.ManaDash))
        {
            Dash(now, backwards);
            return;
        }
        var sinceCharge = _chargedAt is { } at ? now - at : TimeSpan.MaxValue;
        var both = !hasMana && sinceCharge <= BothDashes;   // an ordinary dash and a mana dash at once
        if (!hasMana && sinceCharge > ChargeThenDash)
        {
            Dash(now, backwards);
            return;
        }
        if (now < _manaLockedUntil) return;   // spamming the key must not use them all up
        if (Array.FindIndex(_manaDashes, back => back <= now) is var free and >= 0)
        {
            _manaDashes[free] = now + TimeSpan.FromSeconds(ManaDashSeconds);
            _manaLockedUntil = now + ManaDashLock;
        }
        if (both) Dash(now, backwards);
    }

    /// <summary>One look at the game's "Dodges:" text.</summary>
    /// <param name="present">Null when it can't be told, as with a menu over it.</param>
    public void Dodges(Profile profile, bool? present, bool[,]? number, TimeSpan now)
    {
        var awakened = Traits.IsOn(profile, Traits.DzinDodges) ? Running(profile, "Awakened", now) : null;
        if (awakened is null) _awakened = null;
        if (awakened is not null) AwakenedLook(awakened, present, number, now);
        else if (Traits.IsOn(profile, Traits.Fischeran)) FischeranLook(present, number, now);
    }

    private void FischeranLook(bool? present, bool[,]? number, TimeSpan now)
    {
        if (_fischeran is { } old && now >= old.Started + TimeSpan.FromSeconds(FischeranSeconds)) _fischeran = null;
        if (present is not true)
        {
            if (present is null || _fischeran is not { } state)
            {
                _textGoneSince = null;
                return;
            }
            _textGoneSince ??= now;
            if (now - _textGoneSince < TextGone) return;
            // Gone right after the second to last: the last was used, and with none left there is no text.
            // Otherwise it went for another reason, and the dodges are back.
            if (state.Digits.Left == 0 || (state.Digits.Left == 1 && _textGoneSince - state.ChangedAt <= JustUsed))
                _fischeran = (new DodgeDigits(FischeranDodges, 0), state.Started, state.ChangedAt);
            else _fischeran = null;
            return;
        }
        _textGoneSince = null;
        if (number is null) return;
        if (_fischeran is not { } current)
        {
            // The text first shows after the first hit, which also starts the regeneration.
            var digits = new DodgeDigits(FischeranDodges, FischeranDodges - 1);
            digits.Feed(number);
            _fischeran = (digits, now, now);
        }
        else if (current.Digits.Feed(number)) _fischeran = current with { ChangedAt = now };
    }

    private void AwakenedLook(Move move, bool? present, bool[,]? number, TimeSpan now)
    {
        if (_awakened?.Key != move.Id) (_awakened, _textGoneSince) = ((new DodgeDigits(AwakenedDodges, AwakenedDodges), move.Id, false), null);
        var state = _awakened!.Value;
        if (present is not true)
        {
            if (present is null || !state.Seen)
            {
                _textGoneSince = null;
                return;
            }
            _textGoneSince ??= now;
            if (now - _textGoneSince >= TextGone) EndAwakened(move.Id, now);
            return;
        }
        _textGoneSince = null;
        _awakened = state with { Seen = true };
        if (number is not null && state.Digits.Feed(number) && state.Digits.Left == 0) EndAwakened(move.Id, now);
    }

    private void EndAwakened(string key, TimeSpan now)
    {
        _timers.EndActive(key, now);
        _awakened = null;
    }

    /// <summary>The move of this name, if its effect is running.</summary>
    private Move? Running(Profile profile, string name, TimeSpan now) =>
        profile.Moves.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                                          && _timers.Active(M1Key(m), now) > TimeSpan.Zero);

    /// <summary>The mana dash tag is there whenever it is switched on; dodges only while they are counted.</summary>
    public IEnumerable<ClassTag> ClassTags(Profile profile, TimeSpan now)
    {
        if (_awakened is { } awake && _timers.Active(awake.Key, now) is var left && left > TimeSpan.Zero)
            yield return new ClassTag($"Dodges {awake.Digits.Left}", "dodges", left, _timers.Part(awake.Key, now));
        if (_fischeran is { } fisch && fisch.Started + TimeSpan.FromSeconds(FischeranSeconds) - now is var back && back > TimeSpan.Zero)
            yield return new ClassTag($"Dodges {fisch.Digits.Left}", "dodges", back, back.TotalSeconds / FischeranSeconds);
        if (Traits.IsOn(profile, Traits.ManaDash))
        {
            // The bar is full with all of them ready, else it empties until the next one is back.
            var used = _manaDashes.Where(t => t > now).ToList();
            var next = used.Count > 0 ? used.Min() - now : TimeSpan.Zero;
            yield return new ClassTag($"Dash {ManaDashCount - used.Count}/{ManaDashCount}", "mana", next,
                used.Count > 0 ? next.TotalSeconds / ManaDashSeconds : 1);
        }
    }

    /// <summary>Drops what belongs to a switch that has just been turned off.</summary>
    public void ClearSwitchedOff(Profile profile)
    {
        if (!Traits.IsOn(profile, Traits.Whisperer)) _movement.Remove(MovementAction.DoubleJump.ToString());
        if (!Traits.IsOn(profile, Traits.ManaDash)) Array.Clear(_manaDashes);
        if (!Traits.IsOn(profile, Traits.Fischeran)) _fischeran = null;
        if (!Traits.IsOn(profile, Traits.DzinDodges)) _awakened = null;
    }

    private void ResetClasses()
    {
        Array.Clear(_manaDashes);
        (_manaLockedUntil, _chargedAt, _fischeran, _awakened, _textGoneSince) = (TimeSpan.Zero, null, null, null, null);
    }
}
