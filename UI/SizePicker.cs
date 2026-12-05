using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>A label and a list of sizes in percent.</summary>
public class SizePicker : StackPanel
{
    private readonly TextBlock _label = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 170 };
    private readonly ComboBox _list = new() { MinWidth = 80, Margin = new Thickness(8, 0, 0, 0) };
    private Action<int>? _chosen;   // null while it is being filled in

    public SizePicker()
    {
        Orientation = Orientation.Horizontal;
        Children.Add(_label);
        Children.Add(_list);
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is ComboBoxItem { Tag: int percent }) _chosen?.Invoke(percent);
        };
    }

    public void Setup(string label, int[] choices, int current, Action<int> chosen)
    {
        _chosen = null;
        _label.Text = label;
        System.Windows.Automation.AutomationProperties.SetName(_list, label);
        _list.Items.Clear();
        // A size typed into the file by hand is listed too.
        foreach (var percent in choices.Append(current).Distinct().Order())
            _list.Items.Add(new ComboBoxItem { Content = $"{percent} %", Tag = percent });
        _list.SelectedItem = _list.Items.Cast<ComboBoxItem>().First(item => (int)item.Tag == current);
        _chosen = chosen;
    }
}
