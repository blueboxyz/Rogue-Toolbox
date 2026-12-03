using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>Lets the mouse wheel scroll the page once a list on it can't scroll any further.</summary>
internal static class WheelPassThrough
{
    public static void Attach(Control list) => list.PreviewMouseWheel += (_, e) =>
    {
        if (e.Handled || Inner(list) is { } inner && CanScroll(inner, e.Delta)) return;
        e.Handled = true;
        (VisualTreeHelper.GetParent(list) as UIElement)?.RaiseEvent(
            new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
    };

    private static bool CanScroll(ScrollViewer viewer, int delta) =>
        delta > 0 ? viewer.VerticalOffset > 0 : viewer.VerticalOffset < viewer.ScrollableHeight;

    private static ScrollViewer? Inner(DependencyObject from)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = VisualTreeHelper.GetChild(from, i);
            if ((child as ScrollViewer ?? Inner(child)) is { } found) return found;
        }
        return null;
    }
}
