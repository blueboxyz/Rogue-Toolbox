namespace RogueToolbox;

public enum TimerKind { Cooldown, Starting, Active, M2, Snap, Running, WaitingForEnter, Orbs }

/// <summary>
/// What to show on a slot. Part is how much of the timer is still to go (1 to 0). Note is a short word to
/// write on it, for states that a bar can't show.
/// </summary>
/// <remarks>Shared: the one snap cooldown that all spells wait for, not this move's own.</remarks>
public record SlotTimer(TimerKind Kind, TimeSpan Left, string? Note = null, double Part = 1, bool Guess = false, bool Shared = false);

/// <summary>An extra timer shown above a slot. Tag is a charge name, "m2" or "snap".</summary>
public record RowTimer(string Tag, TimeSpan Left, double Part, bool Shared = false);

// The read-only side of the tracker: what the overlay asks.
public partial class CooldownTracker
{
    public SlotTimer? SlotStatus(Move move, TimeSpan now)
    {
        Advance(now);
        var info = database.Find(move.Name);
        if (info?.ChargeCooldowns is not null)
        {
            // Only the charge that is on can block the move.
            return _charge.Active(now) is { } charge ? Cooldown(TimerKind.Cooldown, ChargeKey(move, charge), now) : null;
        }

        if (_snaps.Running == move.Id) return new SlotTimer(TimerKind.Running, TimeSpan.Zero, "RUN");
        if (_snaps.Waiting == move.Id) return new SlotTimer(TimerKind.WaitingForEnter, _snaps.WaitLeft(now), "ENTER", _snaps.WaitPart(now));
        if (_stance?.MoveId == move.Id)
        {
            var left = _stance.EndsByItself - now;
            return new SlotTimer(TimerKind.Active, left, Part: Math.Clamp(left.TotalSeconds / _stance.Info.StanceMax, 0, 1));
        }
        if (_orbs?.MoveId == move.Id)
            return new SlotTimer(TimerKind.Orbs, TimeSpan.Zero, $"{_orbs.Sent}/{_orbs.Info.SnapOrbs}");

        if (_toggledOn.ContainsKey(move.Id))
            return Cooldown(TimerKind.M2, M2Key(move), now) ?? new SlotTimer(TimerKind.Active, TimeSpan.Zero, "ON");

        return Effect(M1Key(move), now)
               ?? Effect(M2Key(move), now)
               ?? LeftClickTimer(move, info, now)
               ?? (info is { Snap: true, SnapSeparate: false }
                   ? SharedSnap(now)
                   : Cooldown(info is { Snap: true } ? TimerKind.Snap : TimerKind.M2, M2Key(move), now) is { } own
                       ? own with { Guess = own.Kind == TimerKind.Snap && _guessedSnaps.Contains(move.Id) }
                       : null);
    }

    public IEnumerable<RowTimer> RowTimers(Move move, TimeSpan now)
    {
        Advance(now);
        var info = database.Find(move.Name);
        var rows = new List<RowTimer>();
        RowTimer Row(string tag, string key) => new(tag, _timers.Left(key, now), _timers.Part(key, now));

        foreach (var charge in info?.ChargeCooldowns?.Keys ?? Enumerable.Empty<string>())
            rows.Add(Row(charge, ChargeKey(move, charge)));

        // Right-click timers hidden behind the slot's own left-click timer.
        if (LeftClickTimer(move, info, now) is not null)
        {
            if (info is { Split: true }) rows.Add(Row("m2", M2Key(move)));
            if (info is { Snap: true })
                rows.Add(info.SnapSeparate ? Row("snap", M2Key(move)) : new RowTimer("snap", _snaps.Left(now), _snaps.Part(now), Shared: true));
        }
        return rows.Where(r => r.Left > TimeSpan.Zero);
    }

    /// <summary>The longer of the move's own cooldown and, for spells in Khei, the shared cast cooldown.</summary>
    private SlotTimer? LeftClickTimer(Move move, MoveInfo? info, TimeSpan now)
    {
        var key = M1Key(move);
        if (SharesCastCooldown(info) && _timers.Left(CastKey, now) > _timers.Left(key, now)) key = CastKey;
        return Cooldown(TimerKind.Cooldown, key, now);
    }

    private SlotTimer? Cooldown(TimerKind kind, string key, TimeSpan now) =>
        _timers.Left(key, now) is var left && left > TimeSpan.Zero ? new SlotTimer(kind, left, Part: _timers.Part(key, now)) : null;

    private SlotTimer? Effect(string key, TimeSpan now)
    {
        if (_timers.Starting(key, now) is var wait && wait > TimeSpan.Zero)
            return new SlotTimer(TimerKind.Starting, wait, Part: _timers.Part(key, now));
        return _timers.Active(key, now) is var left && left > TimeSpan.Zero
            ? new SlotTimer(TimerKind.Active, left, Part: _timers.Part(key, now))
            : null;
    }

    /// <summary>The snap cooldown every spell waits for, or null.</summary>
    public SlotTimer? SharedSnap(TimeSpan now)
    {
        Advance(now);
        return _snaps.Left(now) is var left && left > TimeSpan.Zero
            ? new SlotTimer(TimerKind.Snap, left, Part: _snaps.Part(now), Guess: _snaps.Guessed, Shared: true)
            : null;
    }
}
