using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>A see-through, click-through, always-on-top window covering the hotbar.</summary>
public class OverlayWindow : Window
{
    private readonly Surface _surface = new();
    private IntPtr _handle;
    private List<SlotBox> _shown = [];
    private Int32Rect _area;
    private long _placedAt, _drawnAt;

    /// <summary>
    /// How soon after a redraw bars that have only drained are drawn again: about 30 times a second. Every redraw
    /// of a see-through window is the whole of it again, which is most of what the app costs while timers run.
    /// </summary>
    private const int DrainEveryMs = 30;

    public OverlayWindow()
    {
        Title = "Rogue Toolbox overlay";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        Content = _surface;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const int ExStyle = -20;
        const long Transparent = 0x20, ToolWindow = 0x80, Layered = 0x80000, NoActivate = 0x08000000;
        _handle = new WindowInteropHelper(this).Handle;
        var style = Native.GetWindowLongPtr(_handle, ExStyle).ToInt64();
        Native.SetWindowLongPtr(_handle, ExStyle, new IntPtr(style | Transparent | ToolWindow | Layered | NoActivate));
        if (_hidden) Native.SetWindowDisplayAffinity(_handle, ExcludeFromCapture);
    }

    private const uint ExcludeFromCapture = 0x11;
    private bool _hidden;

    /// <summary>
    /// Leaves the overlay out of screenshots, recordings and streams. Only needed when the game has to be
    /// scanned by copying the screen.
    /// </summary>
    public void HideFromCapture()
    {
        if (_hidden) return;
        _hidden = true;
        if (_handle != IntPtr.Zero) Native.SetWindowDisplayAffinity(_handle, ExcludeFromCapture);
    }

    /// <summary>
    /// Shows the given boxes (screen pixels). The window covers <paramref name="canvas"/> and stays that size
    /// while boxes come and go: showing, hiding or resizing a see-through window makes it flicker.
    /// Without a canvas it is fitted to the boxes, and hidden when there are none.
    /// </summary>
    public void Display(IReadOnlyList<SlotBox> boxes, Int32Rect? canvas = null)
    {
        if (canvas is null && boxes.Count == 0)
        {
            Conceal();
            return;
        }
        var area = canvas ?? Around(boxes);
        // Now and then put the window back where it belongs and on top, in case something moved it behind.
        if (IsVisible && area == _area && Environment.TickCount64 - _placedAt > 1000) Place(area);
        // Most frames change nothing; redrawing only when something does keeps this cheap.
        if (IsVisible && area == _area)
        {
            if (_shown.SequenceEqual(boxes)) return;
            // A bar or its seconds moving on can wait a moment; anything else is drawn at once.
            if (Environment.TickCount64 - _drawnAt < DrainEveryMs && OnlyDrained(_shown, boxes)) return;
        }
        _drawnAt = Environment.TickCount64;
        Redraws++;
        _shown = [.. boxes];
        if (!IsVisible) Show();

        if (area != _area) Place(area);
        _surface.Boxes = boxes.Select(b => b with { Rect = new Int32Rect(b.Rect.X - area.X, b.Rect.Y - area.Y, b.Rect.Width, b.Rect.Height) }).ToList();
        _surface.InvalidateVisual();
    }

    /// <summary>How many times it has been drawn anew. Used for testing.</summary>
    public int Redraws { get; private set; }

    /// <summary>True when the same boxes are in the same places and only how full they are, or their text, differs.</summary>
    public static bool OnlyDrained(IReadOnlyList<SlotBox> before, IReadOnlyList<SlotBox> after)
    {
        if (before.Count != after.Count) return false;
        for (var i = 0; i < before.Count; i++)
        {
            SlotBox a = before[i], b = after[i];
            // A bar that fills up again is a new timer, and a health bar is news: neither waits.
            if (b.Part > a.Part || a.Style is BoxStyle.Ally || a with { Part = b.Part, Label = b.Label } != b) return false;
        }
        return true;
    }

    private void Place(Int32Rect area)
    {
        const uint NoActivate = 0x10;
        _area = area;
        _placedAt = Environment.TickCount64;
        Native.SetWindowPos(_handle, new IntPtr(-1) /* topmost */, area.X, area.Y, area.Width, area.Height, NoActivate);
    }

    /// <summary>Where the window really is, for the diagnostic log.</summary>
    public string Describe() =>
        !IsVisible ? "hidden"
        : Native.GetWindowRect(_handle, out var r) ? $"at {r.Left},{r.Top} {r.Right - r.Left}x{r.Bottom - r.Top} with {_shown.Count} boxes"
        : "unknown";

    /// <summary>Hides the window altogether, for when the game isn't in front.</summary>
    public void Conceal()
    {
        if (IsVisible) Hide();
        _area = default;   // placed again, on top, when next shown
    }

    private static Int32Rect Around(IReadOnlyList<SlotBox> boxes)
    {
        var left = boxes.Min(b => b.Rect.X);
        var top = boxes.Min(b => b.Rect.Y);
        return new Int32Rect(left, top, boxes.Max(b => b.Rect.X + b.Rect.Width) - left, boxes.Max(b => b.Rect.Y + b.Rect.Height) - top);
    }

    private class Surface : FrameworkElement
    {
        public List<SlotBox> Boxes = [];

        protected override void OnRender(DrawingContext context)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            // Draw in real pixels whatever the Windows display scaling is.
            context.PushTransform(new ScaleTransform(1 / dpi.DpiScaleX, 1 / dpi.DpiScaleY));
            foreach (var box in Boxes)
            {
                var rect = new Rect(box.Rect.X, box.Rect.Y, box.Rect.Width, box.Rect.Height);
                switch (box.Style)
                {
                    case BoxStyle.Slot or BoxStyle.Snap: DrawSlot(context, rect, box); break;
                    case BoxStyle.Tag or BoxStyle.SnapTag: DrawTag(context, rect, box); break;
                    case BoxStyle.Mana: DrawRange(context, rect, box); break;
                    case BoxStyle.Ally: DrawAlly(context, rect, box); break;
                    case BoxStyle.Worth: DrawWorth(context, rect, box); break;
                    case BoxStyle.ManaFrame: DrawManaFrame(context, rect, box.Scale); break;
                    default:
                        context.DrawRectangle(null, new Pen(OverlayTheme.Gold, 2), rect);
                        DrawNumber(context, rect, box.Label, box.Scale);
                        break;
                }
            }
            context.Pop();
        }

        private static readonly Brush Health = OverlayTheme.Solid(0xFF, 0xB0, 0x2B, 0x2D);
        private static readonly Brush Missing = OverlayTheme.Solid(0xE0, 0x54, 0x43, 0x4B);

        /// <summary>The name above a framed red bar, like the game's own health bar.</summary>
        private static void DrawAlly(DrawingContext context, Rect rect, SlotBox box)
        {
            var s = box.Scale;
            var name = Text(box.Label, 12 * s, OverlayTheme.Cream);
            var at = new Point(rect.X + 4 * s, rect.Y);
            context.DrawGeometry(null, new Pen(OverlayTheme.Shadow, 3) { LineJoin = PenLineJoin.Round }, name.BuildGeometry(at));
            context.DrawText(name, at);

            var frame = new Rect(rect.X, rect.Y + 17 * s, rect.Width, rect.Height - 17 * s);
            context.DrawRectangle(OverlayTheme.Brown, new Pen(OverlayTheme.Ink, 1), Rect.Inflate(frame, -0.5, -0.5));
            var inner = Rect.Inflate(frame, -3 * s, -3 * s);
            context.DrawRectangle(Missing, null, inner);
            context.DrawRectangle(Health, null, new Rect(inner.X, inner.Y, inner.Width * Math.Clamp(box.Part, 0, 1), inner.Height));
            context.DrawRectangle(null, new Pen(OverlayTheme.Gold, 1), Rect.Inflate(inner, 0.5 * s, 0.5 * s));
        }

        private static readonly Brush Gain = OverlayTheme.Solid(0xFF, 0x6F, 0xE0, 0x5A);

        private static void DrawWorth(DrawingContext context, Rect rect, SlotBox box)
        {
            var text = Text(box.Label, 15 * box.Scale, Gain);
            var at = new Point(rect.X, rect.Y + (rect.Height - text.Height) / 2);
            context.DrawGeometry(null, new Pen(OverlayTheme.Shadow, 3) { LineJoin = PenLineJoin.Round }, text.BuildGeometry(at));
            context.DrawText(text, at);
        }

        private static void DrawRange(DrawingContext context, Rect rect, SlotBox box)
        {
            context.DrawRectangle(OverlayTheme.Solid(box.Color), null, rect);
            // Gold lines mark exactly where the range starts and ends.
            context.DrawRectangle(OverlayTheme.Gold, null, new Rect(rect.X, rect.Y, rect.Width, 1.5));
            context.DrawRectangle(OverlayTheme.Gold, null, new Rect(rect.X, rect.Bottom - 1.5, rect.Width, 1.5));
            if (box.Label.Length == 0) return;

            var text = Text(box.Label, 9 * box.Scale, OverlayTheme.Cream);
            var at = new Point(rect.X + (rect.Width - text.Width) / 2, rect.Y + (rect.Height - text.Height) / 2);
            context.DrawGeometry(null, new Pen(OverlayTheme.Shadow, 2) { LineJoin = PenLineJoin.Round }, text.BuildGeometry(at));
            context.DrawText(text, at);
        }

        /// <summary>A brown frame with a gold inner line and the hotbar's red diamonds. The middle is left clear.</summary>
        private static void DrawManaFrame(DrawingContext context, Rect rect, double scale)
        {
            context.DrawRectangle(null, new Pen(OverlayTheme.Brown, 5 * scale), Rect.Inflate(rect, -2.5 * scale, -2.5 * scale));
            context.DrawRectangle(null, new Pen(OverlayTheme.Ink, 1), Rect.Inflate(rect, -0.5, -0.5));
            context.DrawRectangle(null, new Pen(OverlayTheme.Gold, 1), Rect.Inflate(rect, -5.5 * scale, -5.5 * scale));

            // A notch every tenth, longer at the quarters.
            var inner = Rect.Inflate(rect, -6 * scale, -6 * scale);
            for (var percent = 10; percent < 100; percent += 10)
            {
                var y = inner.Bottom - inner.Height * percent / 100;
                var length = (percent == 50 ? 8 : 4) * scale;
                context.DrawRectangle(OverlayTheme.Gold, null, new Rect(inner.X, y, length, 1));
                context.DrawRectangle(OverlayTheme.Gold, null, new Rect(inner.Right - length, y, length, 1));
            }

            foreach (var y in new[] { rect.Top + 2 * scale, rect.Bottom - 2 * scale })
            {
                var centre = new Point(rect.X + rect.Width / 2, y);
                context.PushTransform(new RotateTransform(45, centre.X, centre.Y));
                context.DrawRectangle(Diamond, new Pen(OverlayTheme.Ink, 1), new Rect(centre.X - 5 * scale, centre.Y - 5 * scale, 10 * scale, 10 * scale));
                context.Pop();
            }
        }

        private static readonly Brush Diamond = OverlayTheme.Solid(0xFF, 0x9C, 0x1F, 0x1F);

        private static readonly Brush SnapLight = OverlayTheme.Solid(0xFF, 0x8F, 0xF0, 0xFF);
        private static readonly Brush SnapStripe = OverlayTheme.Solid(0x90, 0x8F, 0xF0, 0xFF);
        private static readonly Brush Track = OverlayTheme.Solid(0xB0, 0x3B, 0x2F, 0x20);

        /// <summary>A bar over the slot that drains downwards as the time runs out.</summary>
        private static void DrawSlot(DrawingContext context, Rect rect, SlotBox box)
        {
            // Inset, so the game's own brown slot frame still shows around it.
            var inner = Rect.Inflate(rect, -2, -2);
            var snap = box.Style == BoxStyle.Snap;
            var height = inner.Height * Math.Clamp(box.Part, 0, 1);
            var fill = new Rect(inner.X, inner.Bottom - height, inner.Width, height);

            // The outline stays for the whole timer, so a nearly empty bar is still noticed.
            var colour = OverlayTheme.Solid(Color.FromRgb(box.Color.R, box.Color.G, box.Color.B));
            context.DrawRectangle(null, new Pen(snap ? SnapLight : colour, 2), Rect.Inflate(inner, -1, -1));
            context.DrawRectangle(OverlayTheme.Solid(box.Color), null, fill);
            if (snap) DrawStripes(context, fill, box.Scale);
            // A bright line marks the level.
            context.DrawRectangle(snap ? SnapLight : OverlayTheme.Cream, null, new Rect(fill.X, fill.Y, fill.Width, Math.Min(3, fill.Height)));

            if (box.Label.Length > 0) DrawNumber(context, rect, box.Label, box.Scale);
        }

        private static void DrawStripes(DrawingContext context, Rect area, double scale)
        {
            if (area.Height <= 0 || area.Width <= 0) return;
            context.PushClip(new RectangleGeometry(area));
            var pen = new Pen(SnapStripe, 3 * scale);
            var step = 10 * scale;
            for (var x = area.X - area.Height; x < area.Right; x += step)
                context.DrawLine(pen, new Point(x, area.Bottom), new Point(x + area.Height, area.Y));
            context.Pop();
        }

        private static void DrawTag(DrawingContext context, Rect rect, SlotBox box)
        {
            var snap = box.Style == BoxStyle.SnapTag;
            context.DrawRectangle(OverlayTheme.Parchment, new Pen(OverlayTheme.Brown, 1), Rect.Inflate(rect, -0.5, -0.5));

            var s = box.Scale;
            var centre = new Point(rect.X + 10 * s, rect.Y + rect.Height / 2);
            context.PushTransform(new RotateTransform(45, centre.X, centre.Y));
            context.DrawRectangle(OverlayTheme.Solid(box.Color), new Pen(OverlayTheme.Ink, 1), new Rect(centre.X - 3.5 * s, centre.Y - 3.5 * s, 7 * s, 7 * s));
            context.Pop();

            var start = rect.X + 19 * s;
            if (box.Label.Length > 0)
            {
                var text = Text(box.Label, 11 * s, OverlayTheme.Ink);
                context.DrawText(text, new Point(start, rect.Y + (rect.Height - text.Height) / 2));
                start += text.Width + 4 * s;
            }

            // The bar empties from right to left.
            var track = new Rect(start, rect.Y + rect.Height / 2 - 4 * s, Math.Max(0, rect.Right - 5 * s - start), 8 * s);
            context.DrawRectangle(Track, null, track);
            var fill = new Rect(track.X, track.Y, track.Width * Math.Clamp(box.Part, 0, 1), track.Height);
            context.DrawRectangle(OverlayTheme.Solid(Color.FromRgb(box.Color.R, box.Color.G, box.Color.B)), null, fill);
            if (snap) DrawStripes(context, fill, s * 0.7);
        }

        /// <summary>Large cream text with a dark edge, shrunk if it would not fit.</summary>
        private static void DrawNumber(DrawingContext context, Rect rect, string label, double scale)
        {
            var size = 19 * scale;
            var text = Text(label, size, OverlayTheme.Cream);
            if (text.Width > rect.Width - 8) text = Text(label, size * (rect.Width - 8) / text.Width, OverlayTheme.Cream);
            var at = new Point(rect.X + (rect.Width - text.Width) / 2, rect.Y + (rect.Height - text.Height) / 2);
            context.DrawGeometry(null, new Pen(OverlayTheme.Shadow, 3) { LineJoin = PenLineJoin.Round }, text.BuildGeometry(at));
            context.DrawText(text, at);
        }

        private static FormattedText Text(string label, double size, Brush brush) =>
            new(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, OverlayTheme.Font, size, brush, 1);
    }
}
