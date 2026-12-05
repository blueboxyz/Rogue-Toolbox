using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>Which Roblox something is to run on, by account and character name.</summary>
public class ClientPicker : StackPanel
{
    private const string Automatic = "Automatic (first ticked)";

    private readonly ComboBox _list = new() { MinWidth = 280, Margin = new Thickness(8, 0, 0, 0) };
    private string _shown = "";

    public ClientPicker()
    {
        Orientation = Orientation.Horizontal;
        Children.Add(new TextBlock { Text = "Roblox", VerticalAlignment = VerticalAlignment.Center });
        System.Windows.Automation.AutomationProperties.SetName(_list, "Roblox");
        Children.Add(_list);
        Show([]);
    }

    /// <summary>The picked Roblox's process id, or null for automatic.</summary>
    public int? Chosen => (_list.SelectedItem as ComboBoxItem)?.Tag as int?;

    /// <summary>Lists the running ones. The pick stays while that Roblox is open.</summary>
    public void Show(IReadOnlyList<(int ProcessId, string Label)> clients)
    {
        var state = string.Join(";", clients);
        if (_list.IsDropDownOpen || (state == _shown && _list.Items.Count > 0)) return;
        _shown = state;
        var chosen = Chosen;
        _list.Items.Clear();
        _list.Items.Add(new ComboBoxItem { Content = Automatic });
        // A TextBlock, as a name with "_" in it must not lose the character.
        foreach (var (id, label) in clients) _list.Items.Add(new ComboBoxItem { Content = new TextBlock { Text = label }, Tag = id });
        _list.SelectedItem = _list.Items.Cast<ComboBoxItem>().FirstOrDefault(i => chosen is not null && i.Tag as int? == chosen)
                             ?? _list.Items[0];
    }
}
