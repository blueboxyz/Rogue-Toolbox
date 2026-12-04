using System.Text.RegularExpressions;

namespace RogueToolbox;

// Moves with their own rules: snap casting, stances, Tenebris orbs, Gate and Power Surge.
public partial class CooldownTracker
{
    private Stance? _stance;
    private Orbs? _orbs;
    private TimeSpan _axesFreeUntil, _azureUntil;
    private readonly Dictionary<string, TimeSpan> _toggledOn = [];   // move id, when it was switched on

    // A potion being drunk: its timer, and when the drinking is over.
    private (string Key, TimeSpan Until)? _drink;

    private void CancelDrink(TimeSpan now)
    {
        if (_drink is { } drink && now < drink.Until) _timers.Remove(drink.Key);
        _drink = null;
    }

    // Moves whose own running snap cooldown is only assumed (those that don't share it).
    private readonly HashSet<string> _guessedSnaps = [];

    /// <summary>Seconds to assume for a snap with no known cooldown. Zero: don't guess.</summary>
    public double AssumedSnapCooldown { get; set; }

    /// <summary>Applies whatever happens by itself as time passes.</summary>
    private void Advance(TimeSpan now)
    {
        _snaps.Advance(now);
        if (_stance is not null && now >= _stance.EndsByItself) EndStance(_stance.EndsByItself);
    }

    private void EndStance(TimeSpan at)
    {
        var stance = _stance!;
        _stance = null;
        // Some stances start their cooldown a moment after you are back.
        _timers.Start(stance.MoveId, stance.Cooldown + stance.Info.CooldownDelay, at);
    }

    /// <summary>A right click now would snap what is in hand: no snap going on, and none cooling down.</summary>
    public bool SnapReady(Profile profile, TimeSpan now)
    {
        Advance(now);
        return EquippedMove(profile) is { } move && database.Find(move.Name) is { Snap: true } info
            && _snaps.Running is null && _snaps.Waiting is null && _orbs is null
            && (info.SnapSeparate ? !_timers.IsBusy(M2Key(move), now) : _snaps.CanCast(now));
    }

    /// <summary>
    /// Whether a left click now would cast what is in hand, rather than end a stance or a running snap, or
    /// confirm a snap that waits. (For right clicks, see <see cref="SnapReady"/>.)
    /// </summary>
    public bool LeftClickWouldCast(TimeSpan now)
    {
        Advance(now);
        return _stance is null && _snaps.Running is null && _snaps.Waiting is null;
    }

    private void SnapCast(Move move, MoveInfo info, TimeSpan now)
    {
        var cooldown = move.Cooldown2 ?? info.SnapCooldown;
        var guessed = cooldown is null && AssumedSnapCooldown > 0;
        if (guessed) cooldown = AssumedSnapCooldown;
        if (cooldown is not > 0) return;

        // A snap with its own cooldown remembers for itself whether that was a guess.
        if (info.SnapSeparate)
        {
            if (guessed) _guessedSnaps.Add(move.Id);
            else _guessedSnaps.Remove(move.Id);
        }

        if (info.SnapOrbs > 0) SendOrb(move, info, cooldown.Value, now);
        else if (info.SnapSeparate)
        {
            if (!_timers.IsBusy(M2Key(move), now)) _timers.Start(M2Key(move), cooldown.Value, now);
        }
        else if (!_snaps.CanCast(now)) return;
        else if (info.SnapWaitsForEnter > 0)
        {
            if (_snaps.Waiting is null) _snaps.Wait(move.Id, cooldown.Value, info.SnapWaitsForEnter, now);
        }
        else if (info.SnapRuns) _snaps.Run(move.Id, cooldown.Value, info.SnapEndsOnRelease);
        else _snaps.Lock(cooldown.Value, now, guessed);
    }

    private void SendOrb(Move move, MoveInfo info, double cooldown, TimeSpan now)
    {
        if (_timers.IsBusy(M2Key(move), now)) return;
        if (_orbs?.MoveId != move.Id)
        {
            _orbs = new Orbs(move.Id, now, info, cooldown);   // the cast itself
            return;
        }
        if (!_orbs.Ready(now)) return;

        _orbs = _orbs with { Sent = _orbs.Sent + 1 };
        if (_orbs.Sent < info.SnapOrbs) return;
        _timers.Start(M2Key(move), _orbs.Cooldown, now);
        _orbs = null;
    }

    private bool IsAzure(MoveInfo? info, TimeSpan now) => info is { AzureCooldown: > 0 } && now < _azureUntil;

    /// <summary>Decompose: left click goes in, and a later one comes out.</summary>
    private void Toggle(Move move, MoveInfo info, TimeSpan now)
    {
        if (!_toggledOn.TryGetValue(move.Id, out var since)) _toggledOn[move.Id] = now;
        else if (now - since >= TimeSpan.FromSeconds(info.ToggleLock)) _toggledOn.Remove(move.Id);
    }

    /// <summary>Power Surge: axes have no right-click cooldown while it lasts, and any running one is cleared.</summary>
    private void FreeAxes(Profile profile, double seconds, TimeSpan now)
    {
        _axesFreeUntil = now + TimeSpan.FromSeconds(seconds);
        foreach (var axe in profile.Moves.Where(m => IsAxe(m.Name))) _timers.Remove(M2Key(axe));
    }

    private bool AxeIsFree(Move move, TimeSpan now) => now < _axesFreeUntil && IsAxe(move.Name);

    private static bool IsAxe(string name) => AxeName().IsMatch(name.Trim());

    // "Axe", "Battle Axe", "Greataxe" - but not "Axe Kick".
    [GeneratedRegex("axe$", RegexOptions.IgnoreCase)]
    private static partial Regex AxeName();

    private void ResetSpecials()
    {
        (_stance, _orbs, _axesFreeUntil, _azureUntil) = (null, null, TimeSpan.Zero, TimeSpan.Zero);
        _drink = null;
        _toggledOn.Clear();
        _guessedSnaps.Clear();
        _movement.Clear();
        ResetClasses();
    }
}
