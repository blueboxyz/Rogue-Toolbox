using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace RogueHelper;

/// <summary>The settings window. It connects the other parts; the rules live elsewhere.</summary>
public partial class MainWindow : Window
{
    private readonly Config _config;
    private readonly MoveDatabase _database;
    private readonly CooldownTracker _tracker;
    private readonly HotbarScanService _scanner;
    private readonly GameInput _input;
    private readonly SlotList _slotList;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly OverlayWindow _overlay = new();
    private readonly OverlayWindow _manaOverlay = new();   // the mana bar is far from the hotbar: its own window
    // Its own window too, so that opening the inventory never resizes the hotbar's: resizing flickers.
    private readonly OverlayWindow _inventoryOverlay = new();
    private readonly GameCapture _gameCapture = new();
    private readonly ManaBarWatcher _mana;
    private readonly InventoryWatcher _inventory;
    private readonly FrameLimiter _frames = new(60);   // how often the overlay is redrawn
    private readonly DiagnosticLog _log = new();
    private readonly FrameLimiter _logs = new(2);
    private string _lastError = "";
    private readonly RobloxSession _newestSession = RobloxSession.ForThisUser();
    private RobloxSession _session;   // of the Roblox being played
    private readonly DispatcherTimer _sessionTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly FrameLimiter _scans = new(60);    // how often the hotbar is looked at
    private ObservableCollection<Move> _moves = [];
    private bool _loading, _scanning, _scanAsked;
    // Frame by frame only while Roblox is in front: asking for every frame keeps WPF busy even with nothing to do.
    private readonly DispatcherTimer _watchTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private bool _everyFrame;

    private Profile Current => _config.Profiles[_config.SelectedProfile];

    public MainWindow()
    {
        _session = _newestSession;
        InitializeComponent();
        var database = _database = MoveDatabase.Load(out var databaseWarning);
        _config = Config.Load(out var configWarning);
        _tracker = new CooldownTracker(database);
        _scanner = new HotbarScanService(database, _gameCapture);
        _mana = new ManaBarWatcher(_gameCapture);
        _inventory = new InventoryWatcher(_gameCapture, database);
        _input = new GameInput(() => Listening, ScreenSlots, InventoryClick);
        _slotList = new SlotList(SlotPanel);

        AddDatabaseColumn(database);
        LayoutInputs.Build(LayoutPanel, _config.Bar);
        RobloxOnly.IsChecked = _config.OnlyInRoblox;
        ShowChosenPlace();
        DodgeTimersBox.IsChecked = _config.DodgeTimers;
        M2TimersBox.IsChecked = _config.M2Timers;
        PerfectBlockBox.IsChecked = _config.PerfectBlockTimer;
        SecondsBox.IsChecked = _config.ShowSeconds;
        CooldownTimersBox.IsChecked = _config.CooldownTimers;
        SnapTimersBox.IsChecked = _config.SnapTimers;
        OneSnapBox.IsChecked = _config.OneSnapTimer;
        AssumeSnapBox.IsChecked = _config.AssumeSnapCooldown;
        // Setting the text raises the changed event, which must not run before the box above is set.
        AssumedSnapSecondsBox.Text = _config.AssumedSnapSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ApplyTimerOptions();
        RefreshProfiles();
        WireEvents();
        Status.Text = databaseWarning ?? configWarning ?? "Ready. Your hotbar is read automatically in game.";
        SetUpMacros();
        SetUpPerformance();
        SetUpSharing();
    }

    private void WireEvents()
    {
        // Anything that would start a cooldown needs the hotbar to be on screen: not in menus or loading screens.
        _input.SlotPressed += slot =>
        {
            if (HotbarShowing) _tracker.PressSlot(slot, _clock.Elapsed);
        };
        _input.LeftClick += () =>
        {
            if (HotbarShowing) _tracker.LeftClick(Current, _clock.Elapsed);
        };
        _input.RightClick += () =>
        {
            if (!HotbarShowing) return;
            if (ShiftLocked()) _tracker.Fist(_clock.Elapsed);
            var shield = SnapsWithShield();
            _tracker.RightClick(Current, _clock.Elapsed);
            if (shield) _ = _shield?.RaiseAsync();
        };
        _input.Dash += () =>
        {
            if (HotbarShowing) _tracker.Dash(_clock.Elapsed, _input.MovingBackwards);
        };
        _input.PerfectBlock += () =>
        {
            if (HotbarShowing) _tracker.PerfectBlock(_clock.Elapsed);
        };
        _input.Jump += () =>
        {
            if (HotbarShowing) _tracker.Jump(Current, _clock.Elapsed);
        };
        _input.RightRelease += () => _tracker.RightRelease(_clock.Elapsed);
        _input.ResetRequested += _tracker.Reset;
        _input.Confirmed += () => _tracker.Confirm(_clock.Elapsed);
        _input.ScanRequested += () => _ = ScanAsync(requested: true);
        _slotList.Picked += (slot, moveId) =>
        {
            Current.Slots[slot] = moveId;
            SaveConfig();
        };
        _sessionTimer.Tick += (_, _) => RefreshSession();
        _watchTimer.Tick += (_, _) =>
        {
            var game = GameWindow.IsFocused();
            UpdateEveryFrame(game);
            // Away from the game there is only hiding the overlay and the log to see to.
            if (!game) OnFrame(null, EventArgs.Empty);
        };
        RefreshSession();
        Loaded += (_, _) =>
        {
            _input.Start();
            _watchTimer.Start();
            _sessionTimer.Start();
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        MoveGrid.CommitEdit(DataGridEditingUnit.Row, true);
        SaveConfig();
        _watchTimer.Stop();
        UpdateEveryFrame(false);
        _sessionTimer.Stop();
        _clicker.Release();
        _input.Dispose();
        _running.Dispose();
        _overlay.Close();
        _manaOverlay.Close();
        _inventoryOverlay.Close();
        _gameCapture.Dispose();
        base.OnClosing(e);
    }

    // ---------------- overlay and scanning ----------------

    private bool Listening => !_config.OnlyInRoblox || (GameWindow.IsFocused() && _session.Allows);

    /// <summary>The screen can only be checked while Roblox is in front; elsewhere (testing) assume yes.</summary>
    private bool HotbarShowing => !GameWindow.IsFocused() || _scanner.HotbarVisible || _inventory.IsOpen;

    private double UiScale => OverlayBoxes.ScaleOf(ScreenSlots());

    /// <summary>True when the click belonged to the open inventory.</summary>
    private bool InventoryClick(int x, int y, bool right)
    {
        if (!_inventory.IsOpen) return false;
        var area = GameWindow.Area();
        int inX = x - area.X, inY = y - area.Y;
        bool Inside(Int32Rect r) => inX >= r.X && inX < r.X + r.Width && inY >= r.Y && inY < r.Y + r.Height;

        var card = _inventory.Cards.FirstOrDefault(c => Inside(c.Rect));
        var inPanel = Inside(InventoryWatcher.Panel(area.Width, area.Height, UiScale));
        var result = InventoryClicks.Decide(card is not null, inPanel, right, ShiftLocked());
        if (result == InventoryClickResult.Equip) _tracker.EquipItem(card!.Move?.Id, _clock.Elapsed);
        return result != InventoryClickResult.Cast;
    }

    private async Task WatchInventoryAsync()
    {
        try
        {
            if (await _inventory.RefreshAsync(Current, UiScale, _clock.Elapsed))
            {
                ShowProfile();
                SaveConfig();
            }
            if (!_inventory.IsOpen) return;
            // The enlarged card is what is equipped.
            var selected = _inventory.Cards.FirstOrDefault(c => c.Selected)?.Move?.Id;
            var visible = _inventory.Cards.Where(c => c.Move is not null).Select(c => c.Move!.Id).ToList();
            _tracker.ObserveInventory(selected, visible, _inventory.SeenAt);
        }
        catch (Exception ex)
        {
            Status.Text = "Inventory scan failed: " + ex.Message;
        }
    }

    private void RefreshSession()
    {
        ChooseSession();
        _session.Chosen = _config.ChosenPlace;
        _database.Khei = _session.Place == RogueLineage.Khei;
        GameText.Text = "Detected: " + _session.Description +
            (_scanner.TimesLost > 0 ? $"  |  hotbar lost sight of {_scanner.TimesLost} times" : "") +
            (_mana.Bar is null ? "  |  mana bar not found yet" : "  |  mana bar found") +
            (_inventory.Backpack.Count > 0 ? $"  |  {_inventory.Backpack.Count} items seen in the backpack" : "") +
            (_gameCapture.CopiesScreen ? "  |  window capture failed: overlay hidden from recordings" : "");
    }

    /// <summary>Screen rectangle per slot. A slot that is not on the hotbar has an empty one.</summary>
    private Int32Rect[] ScreenSlots()
    {
        var area = GameWindow.Area();
        // Until the hotbar has been seen, assume it is where the saved box position says.
        var rects = _scanner.Slots.Count > 0
            ? Enumerable.Range(0, Profile.SlotCount).Select(i => _scanner.Slots.GetValueOrDefault(i)).ToArray()
            : HotbarScanner.SlotRects(_config.Bar, area.Width, area.Height);
        return rects.Select(r => r.Width == 0 ? r : new Int32Rect(r.X + area.X, r.Y + area.Y, r.Width, r.Height)).ToArray();
    }

    /// <summary>With Shiftlock on, the cursor is held in the middle of the game. Without it, a right click is camera turning.</summary>
    private static bool ShiftLocked()
    {
        var area = GameWindow.Area();
        var near = Math.Max(24, area.Height / 27);   // 40 pixels at 1080p
        return Native.GetCursorPos(out var cursor)
               && Math.Abs(cursor.X - (area.X + area.Width / 2)) <= near && Math.Abs(cursor.Y - (area.Y + area.Height / 2)) <= near;
    }

    private void UpdateEveryFrame(bool wanted)
    {
        if (wanted == _everyFrame) return;
        _everyFrame = wanted;
        if (wanted) CompositionTarget.Rendering += OnFrame;
        else CompositionTarget.Rendering -= OnFrame;
    }

    // WPF raises this once per screen refresh, which may be well above 60 times a second.
    private void OnFrame(object? sender, EventArgs e)
    {
        // A scan still running means this one is skipped, not queued.
        if (!_scanning && _scans.IsDue(_clock.Elapsed) && GameWindow.IsFocused() && Listening) _ = ScanAsync(requested: false);
        if (GameWindow.IsFocused() && Listening)
        {
            _mana.Refresh(_clock.Elapsed);
            _ = WatchInventoryAsync();
        }
        else _inventory.Close();
        UpdateOverInventory();
        if (_frames.IsDue(_clock.Elapsed))
        {
            UpdateOverlay();
            UpdateAllyOverlay();
        }
        if (_logs.IsDue(_clock.Elapsed)) LogState();
    }

    private void LogState()
    {
        if (!GameWindow.IsFocused())
        {
            _log.Write("Roblox not in front");
            return;
        }
        var area = GameWindow.Area();
        _log.Write($"game {area.Width}x{area.Height} at {area.X},{area.Y} | place allows {_session.Allows} ({_session.Description}) | " +
                   $"hotbar visible {_scanner.HotbarVisible} ({_scanner.LastLook}) | overlay {_overlay.Describe()} | " +
                   $"screen copy {_gameCapture.CopiesScreen}{(_lastError.Length > 0 ? " | last error " + _lastError : "")}");
    }

    private void UpdateOverlay()
    {
        // Only ever draw over Roblox, even when tracking elsewhere is allowed for testing.
        if (!GameWindow.IsFocused() || !Listening)
        {
            _manaOverlay.Conceal();
            _inventoryOverlay.Conceal();
            // The auto clicker works in any Roblox game, so its reminder must too.
            if (GameWindow.IsFocused() && _clicker.Clicking) _overlay.Display([ClickerTag(GameWindow.Area())]);
            else _overlay.Conceal();
            return;
        }
        if (_gameCapture.CopiesScreen)
        {
            _overlay.HideFromCapture();
            _manaOverlay.HideFromCapture();
            _inventoryOverlay.HideFromCapture();
        }
        UpdateManaOverlay();
        // The line-up outlines are the exception to needing a hotbar: they are for when it can't be found.
        var boxes = _scanner.HotbarVisible || AlignBox.IsChecked == true
            ? OverlayBoxes.Build(ScreenSlots(), SlotList.KeyNames, Current, _tracker, _clock.Elapsed, AlignBox.IsChecked == true, _config.ShowSeconds, TimersShown)
            : [];

        // One fixed strip along the bottom of the game holds the hotbar's boxes and the tags above it.
        var area = GameWindow.Area();
        var scale = UiScale;
        var height = Math.Min(area.Height, (int)(400 * Math.Max(1, scale)));
        if (_clicker.Clicking) boxes.Add(ClickerTag(area));
        _overlay.Display(boxes, new Int32Rect(area.X, area.Y + area.Height - height, area.Width, height));
        UpdateInventoryOverlay(area, scale);
    }

    private void UpdateInventoryOverlay(Int32Rect area, double scale)
    {
        if (!_inventory.IsOpen)
        {
            _inventoryOverlay.Conceal();
            return;
        }
        var cards = _inventory.Cards.Where(c => c.Move is not null)
            .Select(c => (new Int32Rect(c.Rect.X + area.X, c.Rect.Y + area.Y, c.Rect.Width, c.Rect.Height), c.Move!));
        var panel = InventoryWatcher.Panel(area.Width, area.Height, scale);
        _inventoryOverlay.Display(OverlayBoxes.BuildInventory(cards, _tracker, _clock.Elapsed, scale, _config.ShowSeconds, TimersShown),
            new Int32Rect(panel.X + area.X, panel.Y + area.Y, panel.Width, panel.Height));
    }

    private void UpdateManaOverlay()
    {
        if (_mana.Bar is not { } bar || !_scanner.HotbarVisible)
        {
            _manaOverlay.Conceal();
            return;
        }
        var area = GameWindow.Area();
        var onScreen = new ManaBar(new Int32Rect(bar.Inside.X + area.X, bar.Inside.Y + area.Y, bar.Inside.Width, bar.Inside.Height));
        // The canvas is the whole bar, so equipping another spell doesn't move the window.
        _manaOverlay.Display(ManaMarks.Build(onScreen, _tracker.EquippedInfo(Current)), ManaMarks.Canvas(onScreen));
    }

    /// <summary>Runs on a timer. F2 (requested) also reads every slot afresh and reports what it saw.</summary>
    private async Task ScanAsync(bool requested)
    {
        if (_scanning)
        {
            _scanAsked |= requested;   // F2 during an automatic scan: do it right after
            return;
        }
        _scanning = true;
        try
        {
            if (requested)
            {
                _scanner.Forget();
                MoveGrid.CommitEdit(DataGridEditingUnit.Row, true);
            }

            var profile = Current;
            var equipped = _tracker.Equipped is { } slot ? profile.Slots[slot] : null;
            var moveCount = profile.Moves.Count;
            var startedAt = _clock.Elapsed;
            var result = await _scanner.ScanAsync(profile, waitForText: requested);
            if (requested) result = await _scanner.ScanAsync(profile, waitForText: true);

            // A different move landed on the equipped key: it is not the one in hand any more.
            if (result.Changed && _tracker.Equipped is { } now && profile.Slots[now] != equipped) _tracker.Unequip();

            // What is actually selected on screen wins over what the key presses suggest.
            var seen = _scanner.Equipped;
            if (seen.Known) _tracker.ObserveEquipped(seen.Slot, startedAt);

            if (result.Changed || profile.Moves.Count != moveCount)
            {
                if (profile == Current) ShowProfile();
                SaveConfig();
            }
            if (requested)
            {
                _slotList.ShowReadings(result.Texts);
                Status.Text = result.Visible > 0
                    ? $"Found {result.Visible} slots and recognised {result.Matched}."
                    : "No hotbar found, so nothing was changed.";
                Status.Text += " Equipped on screen: " +
                    (!seen.Known ? "can't tell yet (equip something once)." : seen.Slot is { } key ? $"key {SlotList.KeyNames[key]}." : "nothing.");
            }
        }
        catch (Exception ex)
        {
            Status.Text = "Scan failed: " + ex.Message;
            _lastError = $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            _scanning = false;
        }
        if (_scanAsked)
        {
            _scanAsked = false;
            await ScanAsync(requested: true);
        }
    }

    // ---------------- profiles and moves ----------------

    private void AddDatabaseColumn(MoveDatabase database) => MoveGrid.Columns.Insert(1, new DataGridTextColumn
    {
        Header = "Database (s)",
        Width = 150,
        IsReadOnly = true,
        Binding = new Binding(nameof(Move.Name)) { Converter = new DatabaseConverter(database), Mode = BindingMode.OneWay },
    });

    private void RefreshProfiles()
    {
        _loading = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = _config.Profiles;
        ProfileBox.SelectedIndex = _config.SelectedProfile;
        _loading = false;
        ShowProfile();
    }

    private void ShowProfile()
    {
        _moves = new ObservableCollection<Move>(Current.Moves);
        MoveGrid.ItemsSource = _moves;
        _slotList.ClearNotes();
        _slotList.Show(Current);
    }

    private void ProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedIndex < 0) return;
        MoveGrid.CommitEdit(DataGridEditingUnit.Row, true);
        _config.SelectedProfile = ProfileBox.SelectedIndex;
        _tracker.Reset();
        ShowProfile();
        SaveConfig();
    }

    private void AddProfile(object sender, RoutedEventArgs e)
    {
        var name = NewProfileName.Text.Trim();
        if (name.Length == 0)
        {
            Status.Text = "Type a name for the new profile first.";
            return;
        }
        _config.Profiles.Add(new Profile { Name = name });
        _config.SelectedProfile = _config.Profiles.Count - 1;
        NewProfileName.Clear();
        _tracker.Reset();
        RefreshProfiles();
        SaveConfig();
    }

    private void DeleteProfile(object sender, RoutedEventArgs e)
    {
        if (_config.Profiles.Count == 1)
        {
            Status.Text = "You need at least one profile.";
            return;
        }
        if (MessageBox.Show(this, $"Delete the profile \"{Current.Name}\" and its moves?", "RogueHelper",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _config.Profiles.RemoveAt(_config.SelectedProfile);
        _config.SelectedProfile = 0;
        _tracker.Reset();
        RefreshProfiles();
        SaveConfig();
    }

    private void MoveEdited(object? sender, DataGridCellEditEndingEventArgs e) =>
        // The grid writes the value after this event, so save once it has.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            Current.Moves = _moves.ToList();
            _slotList.Show(Current);
            SaveConfig();
        });

    private void DeleteMove(object sender, RoutedEventArgs e)
    {
        if (MoveGrid.SelectedItem is not Move move) return;
        MoveGrid.CommitEdit(DataGridEditingUnit.Row, true);
        _moves.Remove(move);
        Current.Moves = _moves.ToList();
        for (var i = 0; i < Profile.SlotCount; i++)
            if (Current.Slots[i] == move.Id) Current.Slots[i] = null;
        _slotList.Show(Current);
        SaveConfig();
    }

    private void TimerOptionChanged(object sender, RoutedEventArgs e)
    {
        _config.DodgeTimers = DodgeTimersBox.IsChecked == true;
        _config.M2Timers = M2TimersBox.IsChecked == true;
        _config.PerfectBlockTimer = PerfectBlockBox.IsChecked == true;
        _config.ShowSeconds = SecondsBox.IsChecked == true;
        _config.CooldownTimers = CooldownTimersBox.IsChecked == true;
        _config.SnapTimers = SnapTimersBox.IsChecked == true;
        _config.OneSnapTimer = OneSnapBox.IsChecked == true;
        _config.AssumeSnapCooldown = AssumeSnapBox.IsChecked == true;
        ApplyTimerOptions();
        SaveConfig();
    }

    private void AssumedSnapSecondsChanged(object sender, TextChangedEventArgs e)
    {
        // The window is still being built when the text is first set.
        if (_config is null || _tracker is null) return;
        var text = AssumedSnapSecondsBox.Text.Replace(',', '.');
        if (!double.TryParse(text, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var seconds)
            || seconds is <= 0 or > 600) return;
        _config.AssumedSnapSeconds = seconds;
        ApplyTimerOptions();
    }

    private TimerView TimersShown => new(_config.CooldownTimers, _config.SnapTimers, _config.OneSnapTimer);

    private void ApplyTimerOptions()
    {
        _tracker.TrackDodges = _config.DodgeTimers;
        _tracker.TrackM2 = _config.M2Timers;
        _tracker.TrackPerfectBlock = _config.PerfectBlockTimer;
        _tracker.AssumedSnapCooldown = _config.AssumeSnapCooldown ? _config.AssumedSnapSeconds : 0;
        _tracker.ClearDisabled();
    }

    private void PlaceChosen(object sender, RoutedEventArgs e)
    {
        // At most one of the two: ticking one takes the other's tick away.
        var box = (CheckBox)sender;
        _config.ChosenPlace = box.IsChecked != true ? null : box == KheiBox ? RogueLineage.Khei : RogueLineage.Gaia;
        ShowChosenPlace();
        RefreshSession();
        SaveConfig();
    }

    private void ShowChosenPlace()
    {
        GaiaBox.IsChecked = _config.ChosenPlace == RogueLineage.Gaia;
        KheiBox.IsChecked = _config.ChosenPlace == RogueLineage.Khei;
    }

    private void RobloxOnlyChanged(object sender, RoutedEventArgs e)
    {
        _config.OnlyInRoblox = RobloxOnly.IsChecked == true;
        _input.ForgetChat();
        SaveConfig();
    }

    private void SaveConfig()
    {
        try
        {
            _config.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status.Text = "Could not save settings: " + ex.Message;
        }
    }
}
