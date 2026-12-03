using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace RogueHelper;

/// <summary>Where macros are made. Running them is <see cref="MacroRunner"/>'s job.</summary>
public partial class MacroWindow : Window
{
    private readonly MacroStore _store;
    private readonly IReadOnlyList<string> _items;
    private Action<MacroKey>? _capture;   // waiting for a key for this
    private bool _showing;

    private Macro? Selected => MacroList.SelectedItem as Macro;

    /// <param name="items">Item names to suggest for the click steps.</param>
    public MacroWindow(MacroStore store, IReadOnlyList<string> items)
    {
        _store = store;
        _items = items;
        InitializeComponent();
        Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height));   // small or scaled screens

        EnabledBox.IsChecked = store.Enabled;
        _showing = true;
        DelayBox.Text = store.StepDelayMs.ToString();
        ClickerBox.IsChecked = store.Clicker.Enabled;
        ClickerRateBox.Text = store.Clicker.ClicksPerSecond.ToString();
        ClickerHoldBox.Text = store.Clicker.HoldMs.ToString();
        RunDirectionsBox.IsChecked = store.Running.Directions;
        BlockRunBox.IsChecked = store.Running.BlockRun;
        CastRunBox.IsChecked = store.Running.CastRun;
        WhenWalkingBox.IsChecked = store.Running.WhenWalking;
        PauseClimbingBox.IsChecked = store.Running.PauseClimbing;
        MoveStackBox.IsChecked = store.Running.MoveStack;
        ChargeSpamBox.IsChecked = store.Running.ChargeSpam;
        ChargeEveryBox.Text = store.Running.ChargeEveryMs.ToString();
        DoubleTapBox.Text = store.Running.DoubleTapMs.ToString();
        ShieldBox.IsChecked = store.Shield.Enabled;
        ShieldGBox.IsChecked = store.Shield.TapG;
        ShieldDelayBox.Text = store.Shield.DelayMs.ToString();
        ShieldHoldBox.Text = store.Shield.HoldMs.ToString();
        _showing = false;
        ShowKeys();
        MacroList.ItemsSource = store.Macros.ToList();
        MacroList.SelectedIndex = store.Macros.Count > 0 ? 0 : -1;
        ShowMacro();
    }

    /// <summary>True while a "set key" button is waiting.</summary>
    public bool Capturing => _capture is not null;

    /// <summary>A key pressed anywhere; only used while this window is in front and waiting for one.</summary>
    public void Offer(MacroKey key)
    {
        if (_capture is not { } use || !IsActive) return;
        _capture = null;
        Note.Text = "";
        if (key != new MacroKey(MacroKeys.Escape, false)) use(key);
        ShowKeys();
    }

    private void Capture(Action<MacroKey> use)
    {
        _capture = use;
        Keyboard.ClearFocus();   // or Space would press the button again
        Note.Text = "Press a key (Escape cancels).";
    }

    private void SetMacroKey(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        Capture(key =>
        {
            var refused = MacroKeys.WhyNotATrigger(key, _store.InventoryKey, _store.ShiftLockKey)
                          ?? (_store.Macros.FirstOrDefault(m => m != macro && m.Key == key) is { } other
                              ? $"\"{other.Name}\" uses that key." : null);
            if (refused is not null) Note.Text = refused;
            else
            {
                macro.Key = key;
                Save();
            }
        });
    }

    private void SetInventoryKey(object sender, RoutedEventArgs e) => Capture(key =>
    {
        _store.InventoryKey = key;
        Save();
    });

    private void SetShiftKey(object sender, RoutedEventArgs e) => Capture(key =>
    {
        _store.ShiftLockKey = key;
        Save();
    });

    private void RunningChanged(object sender, RoutedEventArgs e)
    {
        _store.Running.Directions = RunDirectionsBox.IsChecked == true;
        _store.Running.BlockRun = BlockRunBox.IsChecked == true;
        _store.Running.CastRun = CastRunBox.IsChecked == true;
        _store.Running.WhenWalking = WhenWalkingBox.IsChecked == true;
        _store.Running.PauseClimbing = PauseClimbingBox.IsChecked == true;
        _store.Running.MoveStack = MoveStackBox.IsChecked == true;
        _store.Running.ChargeSpam = ChargeSpamBox.IsChecked == true;
        Save();
    }

    private void ChargeEveryChanged(object sender, TextChangedEventArgs e)
    {
        if (_showing || !int.TryParse(ChargeEveryBox.Text, out var ms) || ms is < 40 or > 1000) return;
        _store.Running.ChargeEveryMs = ms;
        Save();
    }

    private void DoubleTapChanged(object sender, TextChangedEventArgs e)
    {
        // A half typed number is left alone until it is in range.
        if (_showing || !int.TryParse(DoubleTapBox.Text, out var ms) || ms is < 80 or > 600) return;
        _store.Running.DoubleTapMs = ms;
        Save();
    }

    private void ShieldChanged(object sender, RoutedEventArgs e)
    {
        _store.Shield.Enabled = ShieldBox.IsChecked == true;
        _store.Shield.TapG = ShieldGBox.IsChecked == true;
        Save();
    }

    private void ShieldTimeChanged(object sender, TextChangedEventArgs e)
    {
        if (_showing) return;
        // A half typed number is left alone until it is in range.
        if (int.TryParse(ShieldDelayBox.Text, out var delay) && delay is >= 0 and <= 2000) _store.Shield.DelayMs = delay;
        if (int.TryParse(ShieldHoldBox.Text, out var hold) && hold is >= 50 and <= 3000) _store.Shield.HoldMs = hold;
        Save();
    }

    private void ClickerChanged(object sender, RoutedEventArgs e)
    {
        if (_showing) return;
        _store.Clicker.Enabled = ClickerBox.IsChecked == true;
        Save();
    }

    private void ClickerNumberChanged(object sender, TextChangedEventArgs e)
    {
        if (_showing) return;
        if (int.TryParse(ClickerRateBox.Text, out var rate) && rate is >= ClickerSettings.Slowest and <= ClickerSettings.Fastest)
            _store.Clicker.ClicksPerSecond = rate;
        if (int.TryParse(ClickerHoldBox.Text, out var hold) && hold is >= 0 and <= ClickerSettings.LongestHold)
            _store.Clicker.HoldMs = hold;
        Save();
    }

    private void ShowKeys()
    {
        InventoryKeyButton.Content = KeyNames.Of(_store.InventoryKey);
        ShiftKeyButton.Content = KeyNames.Of(_store.ShiftLockKey);
        KeyButton.Content = Selected is { } macro ? KeyNames.Of(macro.Key) : "not set";
    }

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        _store.Enabled = EnabledBox.IsChecked == true;
        Save();
    }

    private void DelayChanged(object sender, TextChangedEventArgs e)
    {
        if (_showing || !int.TryParse(DelayBox.Text, out var ms) || ms is < 10 or > 500) return;
        _store.StepDelayMs = ms;
        Save();
    }

    // Starts as the usual case: fetch an item out of the inventory.
    private void AddMacro(object sender, RoutedEventArgs e) => Add(new Macro
    {
        Name = $"Macro {_store.Macros.Count + 1}",
        Steps =
        [
            new MacroStep { Action = MacroAction.OpenInventory },
            new MacroStep { Action = MacroAction.LeftClickItem, Value = "Sigil Helmet" },
            new MacroStep { Action = MacroAction.CloseInventory },
        ],
    });

    private void AddMenuMacro(object sender, RoutedEventArgs e)
    {
        Add(new Macro { Name = "Menu", Steps = [new MacroStep { Action = MacroAction.ClickMenu }] });
        Note.Text = "Now press the Key button and choose a key for it.";
    }

    private void Add(Macro macro)
    {
        _store.Macros.Add(macro);
        MacroList.ItemsSource = _store.Macros.ToList();
        MacroList.SelectedItem = macro;
        Save();
    }

    private void DeleteMacro(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        if (MessageBox.Show(this, $"Delete \"{macro.Name}\"?", "RogueHelper", MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _store.Macros.Remove(macro);
        MacroList.ItemsSource = _store.Macros.ToList();
        MacroList.SelectedIndex = _store.Macros.Count > 0 ? 0 : -1;
        Save();
    }

    private void MacroPicked(object sender, SelectionChangedEventArgs e)
    {
        _capture = null;
        ShowMacro();
    }

    private void ShowMacro()
    {
        var macro = Selected;
        Editor.IsEnabled = macro is not null;
        NameBox.Text = macro?.Name ?? "";
        MacroOnBox.IsChecked = macro?.Enabled == true;
        BlockKeyBox.IsChecked = macro?.BlockKey == true;
        ExactBox.IsChecked = macro?.ExactTiming == true;
        ShowKeys();
        ShowSteps();
    }

    private void NameChanged(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro || NameBox.Text.Trim() is not { Length: > 0 } name || name == macro.Name) return;
        macro.Name = name;
        MacroList.Items.Refresh();
        Save();
    }

    private void MacroOnChanged(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        macro.Enabled = MacroOnBox.IsChecked == true;
        Save();
    }

    private void MacroOptionChanged(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        macro.BlockKey = BlockKeyBox.IsChecked == true;
        macro.ExactTiming = ExactBox.IsChecked == true;
        Save();
    }

    private void AddStep(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        macro.Steps.Add(new MacroStep { Action = MacroAction.LeftClick });
        ShowSteps();
        Save();
    }

    private static readonly (MacroAction Action, string Label)[] Actions =
    [
        (MacroAction.OpenInventory, "Open inventory"),
        (MacroAction.CloseInventory, "Close inventory"),
        (MacroAction.LeftClickItem, "Left click item"),
        (MacroAction.RightClickItem, "Right click item"),
        (MacroAction.PressSlot, "Press hotbar key"),
        (MacroAction.PressKey, "Press other key"),
        (MacroAction.LeftClick, "Left click in game"),
        (MacroAction.RightClick, "Right click in game"),
        (MacroAction.ClickMenu, "Click Menu button"),
        (MacroAction.Wait, "Wait (ms)"),
    ];

    private void ShowSteps()
    {
        StepPanel.Children.Clear();
        ShowProblem();
        if (Selected is not { } macro) return;

        for (var i = 0; i < macro.Steps.Count; i++)
        {
            var (step, at) = (macro.Steps[i], i);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };

            Button Small(string text, bool enabled, Action click)
            {
                var button = new Button { Content = text, Width = 26, Margin = new Thickness(4, 0, 0, 0), IsEnabled = enabled };
                button.Click += (_, _) =>
                {
                    click();
                    ShowSteps();
                    Save();
                };
                DockPanel.SetDock(button, Dock.Right);
                row.Children.Add(button);
                return button;
            }

            // Docked right to left.
            Small("✕", true, () => macro.Steps.RemoveAt(at));
            Small("↓", at < macro.Steps.Count - 1, () => (macro.Steps[at], macro.Steps[at + 1]) = (macro.Steps[at + 1], step));
            Small("↑", at > 0, () => (macro.Steps[at], macro.Steps[at - 1]) = (macro.Steps[at - 1], step));

            var action = new ComboBox { Width = 160, ItemsSource = Actions.Select(a => a.Label).ToList() };
            action.SelectedIndex = Array.FindIndex(Actions, a => a.Action == step.Action);
            DockPanel.SetDock(action, Dock.Left);
            row.Children.Add(action);
            action.SelectionChanged += (_, _) =>
            {
                step.Action = Actions[action.SelectedIndex].Action;
                step.Value = "";
                ShowSteps();
                Save();
            };

            var isItem = step.Action is MacroAction.LeftClickItem or MacroAction.RightClickItem;
            var value = new ComboBox
            {
                IsEditable = true, IsTextSearchEnabled = false, Margin = new Thickness(6, 0, 0, 0),
                ItemsSource = isItem ? _items
                    : step.Action == MacroAction.PressSlot ? SlotList.KeyNames
                    : step.Action == MacroAction.PressKey ? MacroKeys.NamedKeys.Keys.ToList()
                    : null,
                Text = step.Value,
                Visibility = step.NeedsValue ? Visibility.Visible : Visibility.Hidden,
            };
            value.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) =>
            {
                if (step.Value == value.Text) return;
                step.Value = value.Text;
                ShowProblem();
                Save();
            }));
            row.Children.Add(value);
            StepPanel.Children.Add(row);
        }
    }

    private void ShowProblem() => ProblemText.Text = Selected?.Problem() ?? "";

    private void Save()
    {
        try
        {
            _store.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Note.Text = "Could not save the macros: " + ex.Message;
        }
    }
}
