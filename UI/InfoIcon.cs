using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>
/// A small "i" with more about the thing beside it, shown on hover or keyboard focus. For nice-to-know text only:
/// warnings and anything needed to carry something out stay on the page.
/// </summary>
public class InfoIcon : Control
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(InfoIcon), new PropertyMetadata("", (icon, e) =>
        {
            ((InfoIcon)icon).ToolTip = (string)e.NewValue;
            AutomationProperties.SetHelpText(icon, (string)e.NewValue);
        }));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public InfoIcon()
    {
        AutomationProperties.SetName(this, "More information");
        // At once, and for as long as it takes to read.
        ToolTipService.SetInitialShowDelay(this, 100);
        ToolTipService.SetShowDuration(this, 120_000);
        SetResourceReference(StyleProperty, typeof(InfoIcon));
    }
}
