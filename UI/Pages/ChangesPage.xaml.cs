using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>What changed in each version, from the CHANGELOG.md built into the app.</summary>
public partial class ChangesPage : UserControl
{
    public ChangesPage()
    {
        InitializeComponent();
        foreach (var version in ChangeLog.Parse(BuiltIn())) Versions.Children.Add(Card(version));
    }

    public static string BuiltIn()
    {
        using var reader = new StreamReader(typeof(ChangesPage).Assembly.GetManifestResourceStream("CHANGELOG.md")!);
        return reader.ReadToEnd();
    }

    private static Border Card(VersionNotes version)
    {
        var lines = new StackPanel();
        lines.Children.Add(Line(version.Version, "Heading"));
        foreach (var group in version.Groups)
        {
            if (group.Heading.Length > 0)
            {
                var heading = Line(group.Heading, "Note");
                heading.Margin = new Thickness(0, 4, 0, 2);
                lines.Children.Add(heading);
            }
            foreach (var item in group.Items)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
                var dot = new TextBlock { Text = "\u2022", Margin = new Thickness(2, 0, 7, 0) };
                DockPanel.SetDock(dot, Dock.Left);
                row.Children.Add(dot);
                row.Children.Add(new TextBlock { Text = item, TextWrapping = TextWrapping.Wrap });
                lines.Children.Add(row);
            }
        }
        var card = new Border { Child = lines };
        card.SetResourceReference(StyleProperty, "CardBox");
        return card;
    }

    private static TextBlock Line(string text, string style)
    {
        var line = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        line.SetResourceReference(StyleProperty, style);
        return line;
    }
}
