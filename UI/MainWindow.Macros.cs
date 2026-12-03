using System.Windows;

namespace RogueHelper;

/// <summary>Connecting macros to the rest: which key starts which, and when they may run.</summary>
public partial class MainWindow
{
    private MacroStore _macros = null!;
    private MacroRunner _runner = null!;
    private MacroWindow? _macroWindow;
    private AutoClicker _clicker = null!;
    private RunControls _running = null!;
    private ChargeTapper _charging = null!;
    private volatile bool _overInventory;

    private void SetUpMacros()
    {
        _macros = MacroStore.Load(out var warning);
        if (warning is not null) Status.Text = warning;
        var game = new LiveMacroGame(
            () => GameWindow.IsFocused() && Listening && _scanner.HotbarVisible, _inventory, _gameCapture, _database);
        var sender = new InputSender();
        SetUpShield(sender);
        _runner = new MacroRunner(game, sender);
        // Any Roblox game, as long as it is in front. A running macro has the mouse to itself. These are asked
        // from the clicker's own thread, so they only read things that are safe to read there.
        _clicker = new AutoClicker(sender, _macros.Clicker,
            GameWindow.IsFocused,
            () => !_runner.Running && !_overInventory && GameWindow.IsUnderMouse());
        _input.OwnKeyPressed += OnMacroKey;
        // A run begins only in the game itself; once running, only losing the keyboard ends it.
        _running = new RunControls(sender, _macros.Running,
            () => _scanner.HotbarVisible,
            () => GameWindow.IsFocused() && Listening && !_input.TypingInChat,
            SpellReady, AttackReady, new ClimbWatcher(_gameCapture, () => _mana.Bar));
        // G would end a run, and letting go of it would cut short a charge or a block of your own.
        _charging = new ChargeTapper(_macros.Running,
            () => GameWindow.IsFocused() && Listening && !_input.TypingInChat && HotbarShowing && !_runner.Running
                  && !_input.Blocking && !_running.Running && !_running.Holding(RunKey.G)
                  && _tracker.EquippedInfo(Current) is not { Spell: true },
            down => sender.Key(0x22, false, down));
        _input.Intercept = _running.Intercept;
        _input.InterceptLeft = _running.InterceptLeft;
        _watchTimer.Tick += (_, _) => _running.Check();
        // Only while the macro would really run: in menus and chat the key does what it always did.
        _input.ShouldBlock = key => _macros.Enabled && _macroWindow is not { Capturing: true } && !_input.TypingInChat
                                    && game.CanRun && _macros.Macros.Any(m => m.Enabled && m.BlockKey && m.Key == key);
        _input.OwnLeftButton += down =>
        {
            // Only an attack starts it; letting go is always passed on.
            if (!down || (!_input.TypingInChat && AttackReady())) _ = _charging.Left(down);
            if (!down) _clicker.Release();
            else if (!_input.TypingInChat)
            {
                UpdateOverInventory();
                _clicker.Press();
            }
        };
    }

    /// <summary>
    /// Holding the button on the open inventory is dragging an item, which clicking would break. With Shiftlock
    /// on, the mouse is held in the middle of the game, over the inventory, and means the game.
    /// </summary>
    private void UpdateOverInventory()
    {
        var over = false;
        if (_inventory.IsOpen && Native.GetCursorPos(out var at) && !ShiftLocked())
        {
            var area = GameWindow.Area();
            var panel = InventoryWatcher.Panel(area.Width, area.Height, UiScale);
            int x = at.X - area.X, y = at.Y - area.Y;
            over = x >= panel.X && x < panel.X + panel.Width && y >= panel.Y && y < panel.Y + panel.Height;
        }
        _overInventory = over;
    }

    /// <summary>A spell is in hand and the mouse is where a click casts it: not on the hotbar or the inventory.</summary>
    private bool SpellReady() => _tracker.EquippedInfo(Current) is { Spell: true } && ClickInWorld();

    /// <summary>The same for an attack: anything but a spell in hand.</summary>
    private bool AttackReady() => _tracker.EquippedInfo(Current) is not { Spell: true } && HotbarShowing && ClickInWorld();

    private bool ClickInWorld()
    {
        if (!Native.GetCursorPos(out var at)) return false;
        UpdateOverInventory();
        return !_overInventory && GameWindow.IsUnderMouse()
               && !ScreenSlots().Any(r => at.X >= r.X && at.X < r.X + r.Width && at.Y >= r.Y && at.Y < r.Y + r.Height);
    }

    /// <summary>The on-screen reminder that the auto clicker is on, in the game's bottom right corner.</summary>
    private static SlotBox ClickerTag(Int32Rect area) =>
        new(new Int32Rect(area.X + area.Width - 128, area.Y + area.Height - 26, 120, 18), "Auto click",
            BoxStyle.Tag, System.Windows.Media.Color.FromRgb(160, 40, 35));

    private void OnMacroKey(MacroKey key)
    {
        if (_macroWindow is { Capturing: true })
        {
            _macroWindow.Offer(key);
            return;
        }
        // Escape stops whatever is pressing things.
        if (key == new MacroKey(MacroKeys.Escape, false))
        {
            _runner.Stop();
            _clicker.Release();
            _running.Stop();
            _charging.Stop();
        }
        if (key == _macros.InventoryKey && !_input.TypingInChat) _inventory.Glance(_clock.Elapsed);
        if (!_macros.Enabled || _input.TypingInChat || !GameWindow.IsFocused()) return;
        if (_macros.Macros.FirstOrDefault(m => m.Enabled && m.Key == key) is { } macro) _ = RunMacroAsync(macro);
    }

    private async Task RunMacroAsync(Macro macro)
    {
        if (_runner.Running) return;
        _runner.InventoryKey = _macros.InventoryKey;
        _runner.ShiftLockKey = _macros.ShiftLockKey;
        _runner.StepDelayMs = _macros.StepDelayMs;
        try
        {
            _inventory.Hurry = macro.Steps.Any(s => s.Action is MacroAction.OpenInventory or MacroAction.CloseInventory
                or MacroAction.LeftClickItem or MacroAction.RightClickItem);
            var started = _clock.Elapsed;
            if (await _runner.RunAsync(macro) is { } outcome)
            {
                Status.Text = outcome;
                _log.Write($"macro {outcome} ({(_clock.Elapsed - started).TotalMilliseconds:0} ms)");
            }
        }
        catch (Exception ex)
        {
            Status.Text = "Macro failed: " + ex.Message;
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            _inventory.Hurry = false;
        }
    }

    private void OpenMacros(object sender, RoutedEventArgs e)
    {
        if (_macroWindow is not null)
        {
            _macroWindow.Activate();
            return;
        }
        var items = _inventory.Backpack.Concat(Current.Moves.Select(m => m.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();
        _macroWindow = new MacroWindow(_macros, items) { Owner = this };
        _macroWindow.Closed += (_, _) => _macroWindow = null;
        _macroWindow.Show();
    }
}
