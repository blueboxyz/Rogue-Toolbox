namespace RogueToolbox;

/// <summary>The mana shield after snap Ignis and snap Snarvindur.</summary>
public partial class MainWindow
{
    private ShieldPresser? _shield;

    private void SetUpShield(InputSender sender) =>
        _shield = new ShieldPresser(_macros.Shield,
            () => GameWindow.IsFocused() && Listening && !_input.TypingInChat,
            // Your finger only: GameInput.Blocking hears the shield's own F too, which then never got let go.
            () => _running.Holding(RunKey.F),
            // F goes by way of the running helpers, so that a run goes on through it.
            (scan, down) =>
            {
                if (scan == ShieldPresser.FKey) _running.Shield(down);
                else sender.Key(scan, false, down);
            });

    /// <summary>Asked before the tracker hears of a right click: is it a snap that gets a shield?</summary>
    private bool SnapsWithShield() =>
        _macros.Shield.Enabled && ManaShield.After(_tracker.EquippedInfo(Current)) && _tracker.SnapReady(Current, _clock.Elapsed);
}
