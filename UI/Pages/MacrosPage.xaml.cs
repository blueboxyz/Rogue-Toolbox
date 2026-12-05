using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace RogueToolbox;

/// <summary>Where macros are made. Running them is <see cref="MacroRunner"/>'s job.</summary>
public partial class MacrosPage : UserControl, IKeyPage
{
    private MacroStore _store = null!;
    private Func<IReadOnlyList<string>> _itemNames = null!;
    private Action _save = null!;
    private IReadOnlyList<string> _items = [];
    private Action<MacroKey>? _capture;   // waiting for a key for this
    private bool _showing;

    private Macro? Selected => MacroList.SelectedItem as Macro;

    public MacrosPage()
    {
        InitializeComponent();
        WheelPassThrough.Attach(MacroList);
    }

    /// <param name="items">Item names to suggest for the click steps, asked each time the page is opened.</param>
    public void Setup(MacroStore store, Func<IReadOnlyList<string>> items, Action save)
    {
        (_store, _itemNames, _save) = (store, items, save);
        _showing = true;
        EnabledBox.IsChecked = store.Enabled;
        DelayBox.Text = store.StepDelayMs.ToString();
        _showing = false;
        MacroList.ItemsSource = store.Macros.ToList();
        MacroList.SelectedIndex = store.Macros.Count > 0 ? 0 : -1;
        ShowMacro();
    }

    /// <summary>The page was opened: items seen since last time are suggested too.</summary>
    public void Opened()
    {
        _items = _itemNames();
        ShowSteps();
    }

    /// <summary>The page is being left or the app closed: keeps a typed name and stops waiting for a key.</summary>
    public void Leave()
    {
        NameChanged(this, new RoutedEventArgs());
        _capture = null;
        Note.Text = "";
    }

    /// <summary>True while a "set key" button is waiting.</summary>
    public bool Capturing => _capture is not null;

    /// <summary>A key pressed anywhere; only used while this page is in front and waiting for one.</summary>
    public void Offer(MacroKey key)
    {
        if (_capture is not { } use || !IsVisible || Window.GetWindow(this) is not { IsActive: true }) return;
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
                          ?? _store.UsedBy(key, macro);
            if (refused is not null) Note.Text = refused;
            else
            {
                macro.Key = key;
                _save();
            }
        });
    }

    private void SetInventoryKey(object sender, RoutedEventArgs e) => Capture(key =>
    {
        _store.InventoryKey = key;
        _save();
    });

    private void SetShiftKey(object sender, RoutedEventArgs e) => Capture(key =>
    {
        _store.ShiftLockKey = key;
        _save();
    });

    private void ShowKeys()
    {
        InventoryKeyButton.Content = KeyNames.Of(_store.InventoryKey);
        ShiftKeyButton.Content = KeyNames.Of(_store.ShiftLockKey);
        KeyButton.Content = Selected is { } macro ? KeyNames.Of(macro.Key) : "not set";
    }

    private void OptionChanged(object sender, RoutedEventArgs e)
    {
        _store.Enabled = EnabledBox.IsChecked == true;
        _save();
    }

    private void DelayChanged(object sender, TextChangedEventArgs e)
    {
        if (_showing || !int.TryParse(DelayBox.Text, out var ms) || ms is < 10 or > 500) return;
        _store.StepDelayMs = ms;
        _save();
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

    private void Add(Macro macro)
    {
        _store.Macros.Add(macro);
        MacroList.ItemsSource = _store.Macros.ToList();
        MacroList.SelectedItem = macro;
        _save();
    }

    private void DeleteMacro(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        if (MessageBox.Show(Window.GetWindow(this), $"Delete \"{macro.Name}\"?", "Rogue Toolbox", MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _store.Macros.Remove(macro);
        MacroList.ItemsSource = _store.Macros.ToList();
        MacroList.SelectedIndex = _store.Macros.Count > 0 ? 0 : -1;
        _save();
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
        _save();
    }

    private void MacroOnChanged(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        macro.Enabled = MacroOnBox.IsChecked == true;
        _save();
    }

    private void MacroOptionChanged(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        macro.BlockKey = BlockKeyBox.IsChecked == true;
        macro.ExactTiming = ExactBox.IsChecked == true;
        _save();
    }

    private void AddStep(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } macro) return;
        macro.Steps.Add(new MacroStep { Action = MacroAction.LeftClick });
        ShowSteps();
        _save();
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
        (MacroAction.ClickMenu, "Press Menu (UI navigation)"),
        (MacroAction.Turn180, "Turn 180°"),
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
                var button = new Button { Content = text, Width = 26, Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0), IsEnabled = enabled };
                button.Click += (_, _) =>
                {
                    click();
                    ShowSteps();
                    _save();
                };
                DockPanel.SetDock(button, Dock.Right);
                row.Children.Add(button);
                return button;
            }

            // Docked right to left.
            Small("✕", true, () => macro.Steps.RemoveAt(at));
            Small("↓", at < macro.Steps.Count - 1, () => (macro.Steps[at], macro.Steps[at + 1]) = (macro.Steps[at + 1], step));
            Small("↑", at > 0, () => (macro.Steps[at], macro.Steps[at - 1]) = (macro.Steps[at - 1], step));

            var action = new ComboBox { Width = 145, ItemsSource = Actions.Select(a => a.Label).ToList() };
            action.SelectedIndex = Array.FindIndex(Actions, a => a.Action == step.Action);
            DockPanel.SetDock(action, Dock.Left);
            row.Children.Add(action);
            action.SelectionChanged += (_, _) =>
            {
                step.Action = Actions[action.SelectedIndex].Action;
                step.Value = step.Action == MacroAction.Turn180 ? MacroStep.UsualTurn.ToString() : "";
                ShowSteps();
                _save();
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
                ToolTip = step.Action == MacroAction.Turn180
                    ? "How far the mouse is moved. Turns too little: raise it. Too far: lower it."
                    : null,
            };
            value.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) =>
            {
                if (step.Value == value.Text) return;
                step.Value = value.Text;
                ShowProblem();
                _save();
            }));
            row.Children.Add(value);
            StepPanel.Children.Add(row);
        }
    }

    private void ShowProblem() => ProblemText.Text = Selected?.Problem() ?? "";
}
