namespace RogueToolbox;

/// <summary>Turns "slot key, left click, right click" into cooldowns. No Windows or UI code here.</summary>
public partial class CooldownTracker(MoveDatabase database)
{
    // Keys start with the move id, so a cooldown follows the move around the hotbar.
    private readonly Timers _timers = new();
    private readonly ChargeState _charge = new();
    private readonly SnapState _snaps = new();

    public int? Equipped { get; private set; }

    private string? _item;   // move id of something equipped from the inventory rather than a hotbar key

    public string? EquippedItem => _item;

    public bool EmptyHanded => Equipped is null && _item is null;

    /// <summary>An inventory card was clicked: equip that move, or unequip it if it already was.</summary>
    public void EquipItem(string? moveId, TimeSpan now)
    {
        CancelDrink(now);
        _item = _item == moveId ? null : moveId;
        Equipped = null;
        _pressedAt = now;
    }

    /// <summary>
    /// What the open inventory showed: the move of the enlarged card, or null with <paramref name="visible"/>
    /// saying whether the item thought to be equipped is on screen and plainly not enlarged.
    /// </summary>
    public void ObserveInventory(string? selected, IReadOnlyCollection<string> visible, TimeSpan capturedAt)
    {
        if (_pressedAt is { } pressed && capturedAt < pressed + ScreenDelay) return;
        if (selected is not null) (_item, Equipped) = (selected, null);
        else if (_item is not null && visible.Contains(_item)) _item = null;
    }

    public string? ActiveCharge(TimeSpan now) => _charge.Active(now);

    /// <summary>The database entry of whatever is equipped, or null.</summary>
    public MoveInfo? EquippedInfo(Profile profile) => EquippedMove(profile) is { } move ? database.Find(move.Name) : null;

    /// <summary>The screen needs this long after a key press before it shows the result.</summary>
    private static readonly TimeSpan ScreenDelay = TimeSpan.FromMilliseconds(150);

    private TimeSpan? _pressedAt;

    /// <summary>A hotbar key was pressed: equip that slot, or unequip it if it already was.</summary>
    public void PressSlot(int slot, TimeSpan now = default)
    {
        // Any slot key puts away what is in hand, by unequipping it or by taking out something else.
        CancelDrink(now);
        Equipped = Equipped == slot ? null : slot;
        _item = null;
        _pressedAt = now;
    }

    /// <summary>
    /// What a screenshot taken at <paramref name="capturedAt"/> showed as equipped. It overrules the key
    /// presses, unless it is too soon after one to show its effect.
    /// </summary>
    public void ObserveEquipped(int? slot, TimeSpan capturedAt)
    {
        if (_pressedAt is { } pressed && capturedAt < pressed + ScreenDelay) return;
        // "No hotbar slot is selected" says nothing about an item held from the inventory.
        if (slot is null && _item is not null) return;
        (Equipped, _item) = (slot, null);
    }

    public void LeftClick(Profile profile, TimeSpan now)
    {
        Advance(now);
        if (_stance is not null)
        {
            if (_stance.CanBeEnded(now)) EndStance(now);
            return;   // in a stance, a click does nothing else
        }
        if (_snaps.Stop(now, released: false)) return;   // that click only ends the running snap
        if (EquippedMove(profile) is not { } move) return;
        var info = database.Find(move.Name);

        if (info?.ChargeCooldowns is { } byCharge)
        {
            UseCharge(move, byCharge, now);
            return;
        }

        if (info is { ToggleLock: > 0 })
        {
            Toggle(move, info, now);
            return;
        }

        var m1 = M1Key(move);
        // Awakened can be switched off by clicking it again.
        if (move.Name.Equals("Awakened", StringComparison.OrdinalIgnoreCase)
            && _timers.Active(m1, now) is var on && on > TimeSpan.Zero && on < TimeSpan.FromSeconds((info?.Lasts ?? 0) - 1))
        {
            _timers.EndActive(m1, now);
            return;
        }
        if (_timers.IsBusy(m1, now)) return;   // clicking again doesn't restart it
        if (SharesCastCooldown(info))
        {
            if (_timers.IsBusy(CastKey, now)) return;
            _timers.Start(CastKey, RogueLineage.KheiSpellCastCooldown, now);
        }

        if (info?.Charge is { } charge) _charge.Set(charge, info.ChargeLasts, now);
        if (info is { LocksSnaps: > 0 }) _snaps.Lock(info.LocksSnaps, now);
        if (info is { FreesAxeM2: true }) FreeAxes(profile, info.Lasts, now);

        if (info is { AzureLasts: > 0 }) _azureUntil = now + TimeSpan.FromSeconds(info.AzureLasts);
        var cooldown = IsAzure(info, now) ? info!.AzureCooldown : move.Cooldown ?? info?.Cooldown;
        if (cooldown is not > 0) return;   // weapon or unknown
        if (info is { StanceMax: > 0 })
        {
            _stance = new Stance(move.Id, now, info, cooldown.Value);
            return;
        }
        var lasts = info is { ManaDashLasts: > 0 } && Traits.IsOn(profile, Traits.ManaDash) ? info.ManaDashLasts : info?.Lasts ?? 0;
        var startup = info?.Startup ?? 0;
        _timers.Start(m1, cooldown.Value, now, lasts, startup);
        if (info is { CancelOnUnequip: true }) _drink = (m1, now + TimeSpan.FromSeconds(startup));
        if (SharesWithM2(move, info)) _timers.Start(M2Key(move), cooldown.Value, now, lasts, startup);
    }

    public void RightClick(Profile profile, TimeSpan now)
    {
        Advance(now);
        if (EquippedMove(profile) is not { } move) return;
        var info = database.Find(move.Name);

        if (info is { Snap: true })
        {
            SnapCast(move, info, now);
            return;
        }

        if (!TrackM2 && info is not { M2Always: true }) return;
        if (info is { M2NeedsToggle: true } && !_toggledOn.ContainsKey(move.Id)) return;
        if (AxeIsFree(move, now)) return;
        var cooldown = move.Cooldown2 ?? info?.M2;
        if (cooldown is not > 0 || _timers.IsBusy(M2Key(move), now)) return;
        _timers.Start(M2Key(move), cooldown.Value, now, info?.M2Lasts ?? 0);
        // Shared: M1 goes on the same cooldown. A weapon has no M1 cooldown to share with.
        if (info is not { Split: true } && (move.Cooldown ?? info?.Cooldown) is > 0)
            _timers.Start(M1Key(move), cooldown.Value, now);
    }

    /// <summary>Right click (or R) was let go.</summary>
    public void RightRelease(TimeSpan now) => _snaps.Stop(now, released: true);

    /// <summary>Enter was pressed.</summary>
    public void Confirm(TimeSpan now) => _snaps.Confirm(now);

    public void Unequip() => (Equipped, _item) = (null, null);

    public void Reset()
    {
        _timers.Clear();
        _charge.Clear();
        _snaps.Clear();
        ResetSpecials();
        (Equipped, _item) = (null, null);
        _pressedAt = null;
    }

    private void UseCharge(Move move, Dictionary<string, double> byCharge, TimeSpan now)
    {
        // Each charge has its own cooldown. With no charge on, nothing happens.
        if (_charge.Active(now) is not { } charge || !byCharge.TryGetValue(charge, out var seconds)) return;
        var key = ChargeKey(move, charge);
        if (_timers.IsBusy(key, now)) return;
        _timers.Start(key, seconds, now);   // the charge stays on until it expires or another replaces it
    }

    private bool SharesCastCooldown(MoveInfo? info) =>
        RogueLineage.KheiSpellCastCooldownEnabled && database.Khei && info is { Spell: true };

    private bool SharesWithM2(Move move, MoveInfo? info) =>
        info is not { Split: true } && info is not { Snap: true } && (move.Cooldown2 ?? info?.M2) is > 0;

    private Move? EquippedMove(Profile profile) =>
        _item is not null ? profile.Moves.Find(m => m.Id == _item) : Equipped is { } slot ? profile.MoveInSlot(slot) : null;

    private const string CastKey = "spell cast";   // one timer for every spell

    private string M1Key(Move move) => database.Find(move.Name)?.Group is { } group ? "group:" + group : move.Id;
    private static string M2Key(Move move) => move.Id + ":m2";
    private static string ChargeKey(Move move, string charge) => $"{move.Id}:{charge}";
}
