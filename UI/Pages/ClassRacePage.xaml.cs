using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The race and class switches of the profile in use.</summary>
public partial class ClassRacePage : UserControl
{
    private readonly Dictionary<string, CheckBox> _boxes = [];
    private Func<Profile> _profile = null!;
    private Action _changed = null!;

    public ClassRacePage() => InitializeComponent();

    public void Setup(Func<Profile> profile, Action changed)
    {
        (_profile, _changed) = (profile, changed);
        foreach (var trait in Traits.All)
        {
            var box = new CheckBox
            {
                Content = new TextBlock { Text = $"{trait.Group}: {trait.Label}", TextWrapping = TextWrapping.Wrap },
                VerticalAlignment = VerticalAlignment.Center,
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(box);
            if (trait.Info.Length > 0) row.Children.Add(new InfoIcon { Text = trait.Info });
            box.Click += (_, _) =>
            {
                _profile().Switches[trait.Id] = box.IsChecked == true;
                _changed();
            };
            _boxes[trait.Id] = box;
            (trait.IsClass ? ClassPanel : RacePanel).Children.Add(row);
        }
        Opened();
    }

    /// <summary>The page was opened: another profile may be in use by now.</summary>
    public void Opened()
    {
        var profile = _profile();
        ProfileNote.Text = $"Profile: {profile.Name}";
        foreach (var (id, box) in _boxes) box.IsChecked = Traits.IsOn(profile, id);
    }

    /// <summary>The box of one switch.</summary>
    public CheckBox Box(string id) => _boxes[id];
}
