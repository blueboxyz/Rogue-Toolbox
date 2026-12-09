using System.IO;
using System.Windows;

namespace RogueToolbox;

/// <summary>Connecting macros to the rest: which key starts which, and when they may run.</summary>
public partial class MainWindow
{
    private MacroStore _macros = null!;
    private MacroRunner _runner = null!;
    private AutoClicker _clicker = null!;
    private RunControls _running = null!;
    private ChargeTapper _charging = null!;
    private BardPlayer? _bard;
    private volatile bool _overInventory;

    private void SetUpMacros()
    {
        _macros = MacroStore.Load(out var warning);
        if (warning is not null) Status.Text = warning;
        var game = new LiveMacroGame(
            () => GameWindow.IsFocused() && Listening && _scanner.HotbarVisible, _inventory, _database);
        Macros.Setup(_macros, ItemNames, SaveMacros);
        Casting.Setup(_macros, SaveMacros);
        Movement.Setup(_macros, SaveMacros);
        MenuKeys.Setup(_macros, SaveMacros);
        Bard.Setup(_macros, SaveMacros);
        Clicker.Setup(_macros, SaveMacros);
        ShowSwitches();
        var sender = new InputSender();
        SetUpShield(sender);
        // Any song, but only with the game in front: the mouse is moved onto each note.
        _bard = new BardPlayer(GameWindow.Area, area => _gameCapture.Capture(area, new Int32Rect(0, 0, area.Width, area.Height)),
            new BardMouse(sender), _macros.Bard, () => GameWindow.IsFocused() && Listening,
            () => _macros.Bard.HoldKey is not { IsSet: true } key || KeyState.IsDown(key));
        SetUpFront(sender);
        _runner = new MacroRunner(game, sender);
        // Any Roblox game, as long as it is in front. A running macro has the mouse to itself. These are asked
        // from the clicker's own thread, so they only read things that are safe to read there.
        _clicker = new AutoClicker(sender, _macros.Clicker,
            GameWindow.IsFocused,
            () => !_runner.Running && !Automating && !_overInventory && GameWindow.IsUnderMouse());
        _input.OwnKeyPressed += OnMacroKey;
        // A run begins only in the game itself; once running, only losing the keyboard ends it.
        // Asked on the hook thread as well, so only things safe to read there.
        _running = new RunControls(sender, _macros.Running,
            () => _scanner.HotbarVisible,
            () => GameWindow.IsFocused() && Listening && !_input.TypingInChatNow,
            SpellReady, AttackReady, new ClimbWatcher(_gameCapture, () => _mana.Bar));
        // G would end a run, and letting go of it would cut short a charge or a block of your own.
        _charging = new ChargeTapper(_macros.Running,
            () => GameWindow.IsFocused() && Listening && !_input.TypingInChat && HotbarShowing && !_runner.Running && !Automating
                  && !_input.Blocking && !_running.Running && !_running.Holding(RunKey.G)
                  && _tracker.EquippedInfo(Current) is not { Spell: true },
            down => sender.Key(0x22, false, down));
        _input.Intercept = _running.Intercept;
        _input.InterceptLeft = _running.InterceptLeft;
        SetUpBackfire();
        SetUpFarm(sender);
        SetUpQuiz(sender);
        SetUpPotions(sender);
        _watchTimer.Tick += (_, _) =>
        {
            _running.Check();
            RefreshBlockableKeys();
        };
        RefreshBlockableKeys();
        _input.MayBlock = key => _blockable.Contains(key);
        // Only while the macro would really run: in menus and chat the key does what it always did.
        _input.ShouldBlock = key => !CapturingKey && !_input.TypingInChat
                                    && !Automating && game.CanRun && Blocks(key);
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

    private static readonly TimeSpan ToggleShown = TimeSpan.FromSeconds(1.5);
    private TimeSpan _toggleShownUntil;

    private void ToggleClicker()
    {
        _macros.Clicker.Enabled = !_macros.Clicker.Enabled;
        if (!_macros.Clicker.Enabled) _clicker.Release();
        _toggleShownUntil = _clock.Elapsed + ToggleShown;   // you can't see the app from the game
        Clicker.ShowEnabled();
        SaveMacros();
    }

    private bool ShowClickerTag => _clicker.Clicking || _clock.Elapsed < _toggleShownUntil;

    /// <summary>The auto clicker's words in the game's bottom right corner: clicking, or just switched.</summary>
    private SlotBox ClickerTag(Int32Rect area)
    {
        var size = _config.Sizes.Clicker / 100.0;
        int width = (int)Math.Round(120 * size), height = (int)Math.Round(18 * size);
        return new SlotBox(new Int32Rect(area.X + area.Width - 8 - width, area.Y + area.Height - 8 - height, width, height),
            _clock.Elapsed >= _toggleShownUntil ? "Auto click" : _macros.Clicker.Enabled ? "Clicker on" : "Clicker off",
            BoxStyle.Tag, System.Windows.Media.Color.FromRgb(160, 40, 35), size);
    }

    private void OnMacroKey(MacroKey key)
    {
        if (KeyPages.FirstOrDefault(page => page.Capturing) is { } waiting)
        {
            waiting.Offer(key);
            return;
        }
        // In any program, but not while the key is part of a chat message.
        if (_macros.BringsToFront(key) && !(_input.TypingInChat && GameWindow.IsFocused()))
        {
            _ = WindowFront.BringAsync(this, _frontSender);
            return;
        }
        // Escape stops whatever is pressing things.
        if (key == new MacroKey(MacroKeys.Escape, false))
        {
            // Escape in another program is not meant for the farm, which runs behind it.
            if (GameWindow.IsFocused() || IsActive)
            {
                StopFarm();
                StopQuiz();
                StopPotions();
                if (_potionStop is null) ClosePotionBanner();
            }
            _runner.Stop();
            _clicker.Release();
            _running.Stop();
            _charging.Stop();
        }
        if (key == _macros.InventoryKey && !_input.TypingInChat) _inventory.Glance(_clock.Elapsed);
        // Like the clicker itself, in any Roblox game, and with the macros off.
        if (_macros.Clicker.Toggles(key) && !_input.TypingInChat && GameWindow.IsFocused())
        {
            ToggleClicker();
            return;
        }
        if (_input.TypingInChat || !GameWindow.IsFocused() || Automating) return;
        if (_macros.Menu.Enabled && _macros.Menu.Opens(key))
        {
            _ = RunMacroAsync(_macros.Menu.AsMacro());
            return;
        }
        if (!_macros.Enabled) return;
        if (_macros.Macros.FirstOrDefault(m => m.Enabled && m.Key == key) is { } macro) _ = RunMacroAsync(macro);
    }

    // The keys Blocks could say yes to, kept for the hook thread: any other key is answered there without
    // waiting for this thread. Replaced, never changed.
    private volatile IReadOnlySet<MacroKey> _blockable = new HashSet<MacroKey>();

    private void RefreshBlockableKeys()
    {
        var keys = _macros.Macros.Where(m => _macros.Enabled && m.Enabled && m.BlockKey && m.Key.IsSet).Select(m => m.Key).ToHashSet();
        if (_macros.Menu is { Enabled: true, BlockKey: true, Key.IsSet: true } menu) keys.Add(menu.Key);
        if (!keys.SetEquals(_blockable)) _blockable = keys;
    }

    /// <summary>A key to keep from the game: Auto menu's, or a macro's.</summary>
    private bool Blocks(MacroKey key) =>
        (_macros.Menu is { Enabled: true, BlockKey: true } menu && menu.Opens(key))
        || (_macros.Enabled && _macros.Macros.Any(m => m.Enabled && m.BlockKey && m.Key == key));

    private async Task RunMacroAsync(Macro macro)
    {
        if (_runner.Running) return;
        _runner.InventoryKey = _macros.InventoryKey;
        _runner.ShiftLockKey = _macros.ShiftLockKey;
        _runner.UiKey = _macros.UiKey;
        _runner.StepDelayMs = _macros.StepDelayMs;
        try
        {
            _inventory.Hurry = macro.Steps.Any(s => s.Action is MacroAction.OpenInventory or MacroAction.CloseInventory
                or MacroAction.LeftClickItem or MacroAction.RightClickItem);
            var started = _clock.Elapsed;
            InputDelayLog.Note($"macro {macro.Name} starts");
            if (await _runner.RunAsync(macro) is { } outcome)
            {
                Status.Text = outcome;
                _log.Write($"macro {outcome} ({(_clock.Elapsed - started).TotalMilliseconds:0} ms)");
                InputDelayLog.Note($"macro {outcome} ({(_clock.Elapsed - started).TotalMilliseconds:0} ms)");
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

    private IReadOnlyList<string> ItemNames() => _inventory.Backpack.Concat(Current.Moves.Select(m => m.Name))
        .Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();

    private void SaveMacros()
    {
        ShowSwitches();
        try
        {
            _macros.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status.Text = "Could not save the macros: " + ex.Message;
        }
    }

    /// <summary>
    /// What is switched on that presses keys or clicks: named in the status bar, and a dot in the page list.
    /// </summary>
    private void ShowSwitches()
    {
        var run = _macros.Running;
        var running = run.Directions || run.BlockRun || run.CastRun || run.MoveStack;
        var menu = _macros.Menu.Enabled && _macros.Menu.Key.IsSet;
        var farm = _farmStop is not null;
        var quiz = _quizStop is not null;
        var on = new (string Name, bool On)[]
        {
            ("Anti backfire", _macros.Backfire.Enabled), ("Mana shield", _macros.Shield.Enabled),
            ("Running", running), ("G tapping", run.ChargeSpam), ("Macros", _macros.Enabled),
            ("Auto clicker", _macros.Clicker.Enabled), ("Auto menu", menu), ("Auto bard", _macros.Bard.Enabled),
            ("Day farm", farm), ("Quiz bot", quiz), (_crafting?.Kind.Name ?? "Potion maker", _potionStop is not null),
        }.Where(feature => feature.On).Select(feature => feature.Name).ToList();
        PressingState.Text = on.Count > 0 ? "On: " + string.Join(", ", on) : "Nothing presses keys or clicks for you.";

        var casting = _macros.Backfire.Enabled || _macros.Shield.Enabled;
        var helpers = _macros.Clicker.Enabled || menu || _macros.Bard.Enabled;
        var bots = farm || quiz || _potionStop is not null;
        NavState.SetOn(CombatNav, casting || running || run.ChargeSpam);
        NavState.SetOn(MacrosNav, _macros.Enabled);
        NavState.SetOn(HelpersNav, helpers);
        NavState.SetOn(MacroGroupNav, _macros.Enabled || helpers);
        NavState.SetOn(FarmNav, farm);
        NavState.SetOn(QuizNav, quiz);
        NavState.SetOn(PotionsNav, _crafting == Potions);
        NavState.SetOn(AnvilNav, _crafting == Anvil);
        NavState.SetOn(BotsNav, bots);
        NavState.SetOn(SharingNav, _config.Share.Enabled);
        NavState.SetOn(AppNav, _config.Share.Enabled);
    }
}
