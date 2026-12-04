using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>
/// One line over the last five minutes, newest at the right, in the theme's colours. Stretches with the game in
/// front are shaded. The highest value is named, and pointing at the graph reads that moment.
/// </summary>
public class PerformanceGraph : FrameworkElement
{
    private const double TextSize = 11, Above = 16, Below = 15;
    private static readonly TimeSpan Gap = TimeSpan.FromSeconds(2);   // no line across a longer hole

    private PerformanceSample[] _samples = [];
    private Func<PerformanceSample, double> _value = _ => 0;
    private string _format = "0", _unit = "";
    private double _smallestTop = 1;
    private double? _pointer;

    public void Show(PerformanceHistory history, Func<PerformanceSample, double> value, string format, string unit, double smallestTop)
    {
        (_samples, _value, _format, _unit, _smallestTop) = ([.. history.Samples], value, format, unit, smallestTop);
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _pointer = e.GetPosition(this).X;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _pointer = null;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        // The theme may change at any time, so the colours are looked up as it is drawn.
        var line = Colour("Accent");
        var ink = Colour("Dim");
        var grid = new Pen(Colour("Line"), 1);
        drawing.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // so the whole area is pointed at

        var plot = new Rect(0, Above, ActualWidth, Math.Max(1, ActualHeight - Above - Below));
        var highest = _samples.Length > 0 ? _samples.Max(_value) : 0;
        var top = PerformanceHistory.Top(highest, _smallestTop);
        var now = _samples.Length > 0 ? _samples[^1].At : TimeSpan.Zero;
        double X(TimeSpan at) => plot.Right - (now - at) / PerformanceHistory.Kept * plot.Width;
        double Y(double value) => plot.Bottom - value / top * plot.Height;

        for (var i = 1; i < _samples.Length; i++)
        {
            var (before, sample) = (_samples[i - 1], _samples[i]);
            if (!sample.InGame || sample.At - before.At > Gap) continue;
            var left = Math.Max(plot.Left, X(before.At));
            drawing.DrawRectangle(Colour("Selected"), null, new Rect(left, plot.Top, Math.Max(0, X(sample.At) - left), plot.Height));
        }

        foreach (var part in new[] { 0, 0.5, 1 })
        {
            var y = Math.Round(plot.Bottom - part * plot.Height) + 0.5;
            drawing.DrawLine(grid, new Point(plot.Left, y), new Point(plot.Right, y));
        }

        var shape = new StreamGeometry();
        using (var path = shape.Open())
            for (var i = 0; i < _samples.Length; i++)
            {
                var point = new Point(Math.Max(plot.Left, X(_samples[i].At)), Y(_value(_samples[i])));
                if (i == 0 || _samples[i].At - _samples[i - 1].At > Gap) path.BeginFigure(point, false, false);
                else path.LineTo(point, true, true);
            }
        drawing.DrawGeometry(null, new Pen(line, 1.5) { LineJoin = PenLineJoin.Round }, shape);

        Write(drawing, $"{top:0.##} {_unit}", ink, 0, 0);
        Write(drawing, "5 min ago", ink, 0, plot.Bottom + 1);
        Write(drawing, "now", ink, plot.Right, plot.Bottom + 1, alignRight: true);

        var reading = _samples.Length > 0 ? $"highest {highest.ToString(_format)} {_unit}" : "no readings yet";
        if (_pointer is { } pointer && _samples.Length > 0)
        {
            var near = _samples.MinBy(s => Math.Abs(X(s.At) - pointer))!;
            var at = new Point(X(near.At), Y(_value(near)));
            drawing.DrawLine(new Pen(ink, 1), new Point(at.X, plot.Top), new Point(at.X, plot.Bottom));
            drawing.DrawEllipse(line, null, at, 4, 4);
            reading = $"{(now - near.At).TotalSeconds:0} s ago: {_value(near).ToString(_format)} {_unit}" +
                      (near.InGame ? ", in game" : "");
        }
        Write(drawing, reading, ink, plot.Right, 0, alignRight: true);
    }

    private Brush Colour(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

    private void Write(DrawingContext drawing, string text, Brush ink, double x, double y, bool alignRight = false)
    {
        var written = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), TextSize, ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        drawing.DrawText(written, new Point(alignRight ? x - written.Width : x, y));
    }
}
