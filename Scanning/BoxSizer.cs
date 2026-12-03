using System.Windows;

namespace RogueToolbox;

/// <summary>
/// The game animates the selected slot through many sizes. A box that follows each one looks like it is
/// resizing, so boxes come in just two sizes: the usual one and the selected one.
/// </summary>
public class BoxSizer
{
    private readonly HashSet<int> _enlarged = [];
    private int _selectedWidth, _selectedHeight;   // the largest a selected slot has been seen

    /// <summary>The measured rectangle, resized about its centre to one of the two sizes.</summary>
    /// <param name="rowCentre">
    /// The height of the middle of the other, unselected slots. A selected slot grows about that same line, and
    /// theirs is steadier than its own measurement.
    /// </param>
    public Int32Rect Fit(int slot, Int32Rect measured, int usualWidth, int usualHeight, int? rowCentre = null)
    {
        var growth = measured.Width - usualWidth;
        // Different thresholds going up and coming down, so a size in between doesn't flip back and forth.
        if (growth >= 4) _enlarged.Add(slot);
        else if (growth <= 2) _enlarged.Remove(slot);

        int width = usualWidth, height = usualHeight;
        if (_enlarged.Contains(slot))
        {
            // Never beyond what selecting could explain.
            _selectedWidth = Math.Clamp(Math.Max(_selectedWidth, measured.Width), usualWidth + 4, usualWidth * 5 / 4);
            _selectedHeight = Math.Clamp(Math.Max(_selectedHeight, measured.Height), usualHeight + 4, usualHeight * 5 / 4);
            (width, height) = (_selectedWidth, _selectedHeight);
        }

        return new Int32Rect(
            measured.X + (measured.Width - width) / 2,
            (rowCentre ?? measured.Y + measured.Height / 2) - height / 2,
            width, height);
    }

    public void Forget()
    {
        _enlarged.Clear();
        _selectedWidth = _selectedHeight = 0;
    }
}
