using System.Windows;

namespace RogueToolbox;

/// <summary>Marks an entry of the page list whose page has something switched on: it gets a dot.</summary>
public static class NavState
{
    public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached(
        "On", typeof(bool), typeof(NavState), new PropertyMetadata(false));

    public static bool GetOn(DependencyObject item) => (bool)item.GetValue(OnProperty);

    public static void SetOn(DependencyObject item, bool value) => item.SetValue(OnProperty, value);
}
