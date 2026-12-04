namespace RogueToolbox;

/// <summary>
/// Anti backfire: a spell cast is kept from the game while the mana bar is outside its range.
/// Whether a cast now would be kept is worked out every frame on the UI thread; R's keyboard hook and the click
/// filter only read that answer, because every key and click waits for them.
/// Clicks can only be held back with the Interception driver installed (see <see cref="ClickFilter"/>);
/// without it, only R snaps are.
/// </summary>
public partial class MainWindow
{
    private readonly AntiBackfire _backfire = new();   // used on the hook and filter threads, under its lock
    private readonly ClickFilter _clickFilter = new();
    private const int RKey = 0x13;

    /// <summary>An older mana reading than this is not trusted: then the cast goes through.</summary>
    private static readonly TimeSpan FreshMana = TimeSpan.FromMilliseconds(200);

    /// <summary>An older answer than this is not used by the hook: the game may have moved on.</summary>
    private static readonly TimeSpan FreshAnswer = TimeSpan.FromMilliseconds(150);

    /// <summary>What a normal cast and a snap cast would get right now, and why.</summary>
    private sealed record BackfireAnswer(TimeSpan At, Verdict Cast, Verdict Snap);

    /// <summary>
    /// Whether to keep a click, why, and what a click let through does: starts a cast of <paramref name="Spell"/>,
    /// or ends or cancels the one going on.
    /// </summary>
    private sealed record Verdict(bool Keep, string Why, string? Spell = null, bool Cancels = false);

    /// <summary>A cast that went through and may still be going on: the next click ends or cancels it. UI thread only.</summary>
    private readonly CastWatch _castWatch = new();

    private volatile BackfireAnswer? _backfireAnswer;

    private void SetUpBackfire()
    {
        _clickFilter.Keep = (right, down) => KeepNow(right ? CastButton.Right : CastButton.Left, down);
        _log.Write($"click filter: {_clickFilter.Status}, mouse filter in Windows: {DriverSetup.Installed()}, " +
                   $"installed by this app: {DriverSetup.InstalledByApp()}, driver file: {DriverSetup.DriverFile() ?? "none"}");
        Helpers.DriverRequested = install => _ = SetUpDriver(install);
        ShowClickBlocking();
        // R is a right click to the game: a snap cast too. Its repeats follow the press.
        _input.KeepKey = (scan, extended, down) => scan == RKey && !extended && KeepNow(CastButton.RKey, down);
    }

    /// <summary>Whether clicks can be held back, and the install buttons, on the Helpers page.</summary>
    private void ShowClickBlocking()
    {
        var installed = DriverSetup.Installed();
        var text = _clickFilter.Status switch
        {
            ClickFilter.State.Ready when !installed => "Click blocking: on until the next restart, then off (the driver has been uninstalled).",
            ClickFilter.State.Ready when !DriverSetup.InstalledByApp() =>
                "Click blocking: ready. Left and right clicks are held back too. The Interception driver was already on this PC, not installed from here: another program may have put it there and use it too.",
            ClickFilter.State.Ready => "Click blocking: ready. Left and right clicks are held back too.",
            ClickFilter.State.NoDriver when installed => "Click blocking: the driver is installed. Restart the PC to start it.",
            ClickFilter.State.NoDriver => "Click blocking: off. Only R snaps are held back, because Roblox sees clicks before the app can stop them. Installing the Interception driver lets the app hold back clicks too.",
            _ => "Click blocking: interception.dll is missing or has been changed. Only R snaps are held back.",
        };
        Helpers.ShowClickBlocking(text, installed, _clickFilter.Status != ClickFilter.State.NoLibrary);
    }

    private async Task SetUpDriver(bool install)
    {
        Status.Text = install ? "Installing the click blocking driver..." : "Uninstalling the click blocking driver...";
        var problem = await DriverSetup.Run(install);
        _log.Write($"click filter driver {(install ? "install" : "uninstall")}: {problem ?? "done"}");
        Status.Text = problem ?? (install ? "Driver installed. Restart the PC to start click blocking."
            : "Driver uninstalled. Restart the PC to finish.");
        ShowClickBlocking();
    }

    /// <summary>On the hook or filter thread: keeps the press, and its release, when the latest answer says so.</summary>
    private bool KeepNow(CastButton button, bool down)
    {
        if (!_macros.Backfire.Enabled) return false;
        lock (_backfire)
            return _backfire.Keep(button, down, () =>
            {
                var snap = button != CastButton.Left;
                var answer = _backfireAnswer;
                var verdict = answer is null || _clock.Elapsed - answer.At > FreshAnswer
                    ? new Verdict(false, "no recent check")
                    : snap ? answer.Snap : answer.Cast;
                var (keep, why) = (verdict.Keep, verdict.Why);
                var at = _clock.Elapsed;
                Dispatcher.BeginInvoke(() =>
                {
                    // Only presses are asked about here: the next press after a cast is its end.
                    if (verdict.Cancels) _castWatch.End();
                    else if (!keep && verdict.Spell is { } spell) _castWatch.Cast(spell, at);
                    _log.Write($"anti backfire, {(snap ? "snap" : "cast")}: {(keep ? "KEPT" : "let through")}: {why}");
                    if (keep) Status.Text = $"Anti backfire kept a {(snap ? "snap" : "cast")}: {why}.";
                });
                return keep;
            });
    }

    /// <summary>Called every frame: reads the mana while it could be needed, and works out the answer.</summary>
    private void UpdateBackfire()
    {
        _clickFilter.Active = _macros.Backfire.Enabled;
        if (!_macros.Backfire.Enabled)
        {
            _backfireAnswer = null;
            _castWatch.End();
            return;
        }
        if (GameWindow.IsFocused() && Listening && _scanner.HotbarVisible && _tracker.EquippedInfo(Current) is { Spell: true })
            _manaProbe.Refresh(_clock.Elapsed);
        var now = _clock.Elapsed;
        // Without a fresh reading the mana's speed is not known.
        _castWatch.Update(now, HotbarShowing ? _tracker.EquippedInfo(Current)?.Name : null,
            _manaProbe.Level(now, FreshMana) is null ? 0 : _manaProbe.Trend.Speed);
        _backfireAnswer = new BackfireAnswer(now, Judge(snap: false), Judge(snap: true));
    }

    /// <summary>True only when everything is known and says the cast would backfire.</summary>
    private Verdict Judge(bool snap)
    {
        if (snap && !_macros.Backfire.Snaps) return new Verdict(false, "snaps are switched off");
        if (!GameWindow.IsFocused() || !Listening) return new Verdict(false, "not in the game");
        if (_input.TypingInChat) return new Verdict(false, "typing in chat");
        if (!_scanner.HotbarVisible) return new Verdict(false, "no hotbar on screen");
        if (_inventory.IsOpen) return new Verdict(false, "inventory open");
        // A click on a hotbar slot equips it. (R has no place, but is never pressed over a slot to equip it.)
        if (Native.GetCursorPos(out var at)
            && ScreenSlots().Any(r => at.X >= r.X && at.X < r.X + r.Width && at.Y >= r.Y && at.Y < r.Y + r.Height))
            return new Verdict(false, "mouse on a hotbar slot", Cancels: true);   // equips or puts away: the cast is over
        var now = _clock.Elapsed;
        var held = _tracker.EquippedInfo(Current);
        if (held is not { Spell: true } spell) return new Verdict(false, $"no spell in hand ({held?.Name ?? "nothing known"})");
        var range = snap ? spell.SnapMana : spell.CastMana;
        if (range is not [var low, var high]) return new Verdict(false, $"{spell.Name} has no known {(snap ? "snap" : "cast")} range");
        // Only a real new cast: not ending a running snap, and not sending orbs, which can't always be told
        // from a new snap (their cooldown may be unknown), so orb spells are never stopped from snapping.
        if (snap && spell.SnapOrbs > 0) return new Verdict(false, $"{spell.Name} sends orbs");
        if (snap ? !_tracker.SnapReady(Current, now) : !_tracker.LeftClickWouldCast(now))
            return new Verdict(false, snap ? "snap not ready, or one is going on" : "ends a running snap or stance");
        var needs = $"{spell.Name} needs {low:0}-{high:0} %";
        if (_castWatch.Going) return new Verdict(false, "the last cast may still be going on, so this click ends or cancels it", Cancels: true);
        if (_manaProbe.Level(now, FreshMana) is null || _manaProbe.Trend.At(now) is not { } level)
            return new Verdict(false, $"no fresh mana reading ({(_mana.Bar is null ? "mana bar not found" : _manaProbe.Describe(now))}), {needs}", spell.Name);
        // The mana at this moment, from the last reading and where it was heading.
        var trend = _manaProbe.Trend;
        var read = trend.Last is { } last ? $"read {last.Mana:0} % {(now - last.At).TotalMilliseconds:0} ms ago, {trend.Speed:+0;-0} % a second" : "";
        var keep = AntiBackfire.OutOfRange(spell, snap, trend.Last?.Mana, level);
        return new Verdict(keep, $"mana {level:0} % ({read}), {needs}", spell.Name);
    }
}
