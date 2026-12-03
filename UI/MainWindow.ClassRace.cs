namespace RogueToolbox;

/// <summary>Feeding the race and class rules that need the screen: dodge counters and mana dashes.</summary>
public partial class MainWindow
{
    private DodgeWatcher _dodges = null!;
    private ManaProbe _manaProbe = null!;

    private void SetUpClassRace()
    {
        _dodges = new DodgeWatcher(_gameCapture);
        _manaProbe = new ManaProbe(_gameCapture, () => _mana.Bar);
        ClassRace.Setup(() => Current, () =>
        {
            _tracker.ClearSwitchedOff(Current);
            SaveConfig();
        });
        _input.ChargePressed += () => _tracker.ChargePressed(_clock.Elapsed);
        _input.Dash += () =>
        {
            if (HotbarShowing) _tracker.Dash(Current, _clock.Elapsed, _input.MovingBackwards, _manaProbe.HasMana(_clock.Elapsed));
        };
    }

    /// <summary>Called every frame while the game is being played. Only looks for what is switched on.</summary>
    private void LookForClassRace()
    {
        if (!_scanner.HotbarVisible) return;
        var profile = Current;
        if (Traits.IsOn(profile, Traits.ManaDash)) _manaProbe.Refresh(_clock.Elapsed);
        if (_inventory.IsOpen || !(Traits.IsOn(profile, Traits.Fischeran) || Traits.IsOn(profile, Traits.DzinDodges))) return;
        var now = _clock.Elapsed;
        _dodges.Refresh(now, _scanner.Slots.Values.Where(s => s.Width > 0).ToList(), UiScale,
            (present, number) => _tracker.Dodges(profile, present, number, now));
    }
}
