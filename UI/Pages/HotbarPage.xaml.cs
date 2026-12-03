using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>Profiles, which move is on which key, and the moves with your own cooldowns.</summary>
public partial class HotbarPage : UserControl
{
    private Config _config = null!;
    private Action _save = null!, _profileSwitched = null!;
    private Action<string> _say = null!;
    private SlotList _slotList = null!;
    private ObservableCollection<Move> _moves = [];
    private bool _loading;

    private Profile Current => _config.Profiles[_config.SelectedProfile];

    public HotbarPage()
    {
        InitializeComponent();
        WheelPassThrough.Attach(MoveGrid);
        // A column's editor doesn't pick up the theme by itself: in dark it would be a white box.
        MoveGrid.PreparingCellForEdit += (_, e) => (e.EditingElement as TextBox)?.SetResourceReference(StyleProperty, "CellInput");
    }

    /// <param name="profileSwitched">Another profile is in use: running timers no longer mean anything.</param>
    /// <param name="say">A line for the status bar.</param>
    public void Setup(Config config, MoveDatabase database, Action save, Action profileSwitched, Action<string> say)
    {
        (_config, _save, _profileSwitched, _say) = (config, save, profileSwitched, say);
        _slotList = new SlotList(LeftSlots, RightSlots);
        _slotList.Picked += (slot, moveId) =>
        {
            Current.Slots[slot] = moveId;
            _save();
        };
        MoveGrid.Columns.Insert(1, new DataGridTextColumn
        {
            Header = "Database (s)",
            Width = 150,
            IsReadOnly = true,
            Binding = new Binding(nameof(Move.Name)) { Converter = new DatabaseConverter(database), Mode = BindingMode.OneWay },
        });
        RefreshProfiles();
    }

    /// <summary>Finishes a cell still being typed in.</summary>
    public void CommitEdit() => MoveGrid.CommitEdit(DataGridEditingUnit.Row, true);

    /// <summary>What the last scan read on each slot.</summary>
    public void ShowReadings(string[] texts) => _slotList.ShowReadings(texts);

    public void ShowProfile()
    {
        _moves = new ObservableCollection<Move>(Current.Moves);
        MoveGrid.ItemsSource = _moves;
        _slotList.ClearNotes();
        _slotList.Show(Current);
    }

    private void RefreshProfiles()
    {
        _loading = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = _config.Profiles;
        ProfileBox.SelectedIndex = _config.SelectedProfile;
        _loading = false;
        ShowProfile();
    }

    private void ProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedIndex < 0) return;
        CommitEdit();
        _config.SelectedProfile = ProfileBox.SelectedIndex;
        _profileSwitched();
        ShowProfile();
        _save();
    }

    private void AddProfile(object sender, RoutedEventArgs e)
    {
        var name = NewProfileName.Text.Trim();
        if (name.Length == 0)
        {
            _say("Type a name for the new profile first.");
            return;
        }
        _config.Profiles.Add(new Profile { Name = name });
        _config.SelectedProfile = _config.Profiles.Count - 1;
        NewProfileName.Clear();
        _profileSwitched();
        RefreshProfiles();
        _save();
    }

    private void DeleteProfile(object sender, RoutedEventArgs e)
    {
        if (_config.Profiles.Count == 1)
        {
            _say("You need at least one profile.");
            return;
        }
        if (MessageBox.Show(Window.GetWindow(this), $"Delete the profile \"{Current.Name}\" and its moves?", "Rogue Toolbox",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _config.Profiles.RemoveAt(_config.SelectedProfile);
        _config.SelectedProfile = 0;
        _profileSwitched();
        RefreshProfiles();
        _save();
    }

    private void MoveEdited(object? sender, DataGridCellEditEndingEventArgs e) =>
        // The grid writes the value after this event, so save once it has.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            Current.Moves = _moves.ToList();
            _slotList.Show(Current);
            _save();
        });

    private void DeleteMove(object sender, RoutedEventArgs e)
    {
        if (MoveGrid.SelectedItem is not Move move) return;
        CommitEdit();
        _moves.Remove(move);
        Current.Moves = _moves.ToList();
        for (var i = 0; i < Profile.SlotCount; i++)
            if (Current.Slots[i] == move.Id) Current.Slots[i] = null;
        _slotList.Show(Current);
        _save();
    }
}
