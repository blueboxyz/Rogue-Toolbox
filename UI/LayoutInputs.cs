using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The number boxes that nudge the overlay's position.</summary>
internal static class LayoutInputs
{
    public static void Build(Panel panel, BarLayout bar)
    {
        Add("Move right", bar.OffsetX, v => bar.OffsetX = (int)v);
        Add("Move down", bar.OffsetY, v => bar.OffsetY = (int)v);
        Add("Box width", bar.Width, v => bar.Width = Math.Max(10, (int)v));
        Add("Box height", bar.Height, v => bar.Height = Math.Max(10, (int)v));
        Add("Slot spacing", bar.Pitch, v => bar.Pitch = Math.Max(10, v));

        void Add(string label, double value, Action<double> set)
        {
            var input = new TextBox { Width = 50, Margin = new Thickness(4, 0, 14, 4), Text = value.ToString(CultureInfo.InvariantCulture) };
            input.TextChanged += (_, _) =>
            {
                if (double.TryParse(input.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    && Math.Abs(number) < 10000)
                    set(number);
            };
            panel.Children.Add(new TextBlock { Text = label });
            panel.Children.Add(input);
        }
    }
}
