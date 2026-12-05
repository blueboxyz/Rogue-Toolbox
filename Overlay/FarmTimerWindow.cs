using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>
/// The day farm's countdown: a small tag over every program, in the overlay's style. It can be dragged, never
/// takes the keyboard, and is remembered where it was left.
/// </summary>
public class FarmTimerWindow : Window
{
    private const double Wide = 230;
    private static readonly Brush Warning = OverlayTheme.Solid(0xFF, 0xA0, 0x28, 0x23);

    private readonly FarmSettings _settings;
    private readonly Action _save;
    private readonly Border _frame;
    private readonly TextBlock _title = Line(12), _time = Line(20), _note = Line(11);
    private IntPtr _handle;
    private Native.Point _grabbed;   // from the window's corner to the mouse, while it is dragged
    private bool _stopped;

    public FarmTimerWindow(FarmSettings settings, Action save)
    {
        _settings = settings;
        _save = save;
        Title = "Rogue Toolbox day farm timer";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Width = Wide;
        SizeToContent = SizeToContent.Height;
        Cursor = Cursors.SizeAll;
        var lines = new StackPanel();
        lines.Children.Add(_title);
        lines.Children.Add(_time);
        lines.Children.Add(_note);
        Content = _frame = new Border
        {
            Background = OverlayTheme.Parchment, BorderBrush = OverlayTheme.Brown, BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 4, 8, 5), Child = lines,
        };
        MouseLeftButtonDown += Grab;
        MouseMove += Drag;
        MouseLeftButtonUp += (_, _) => ReleaseMouseCapture();
        MouseRightButtonUp += (_, _) =>
        {
            if (_stopped) Close();
        };
    }

    private double _size = 1;

    /// <summary>Your chosen size; 1 is as usual.</summary>
    public void Resize(double size)
    {
        if (size == _size) return;
        _size = size;
        Width = Wide * size;
        _frame.LayoutTransform = new ScaleTransform(size, size);
    }

    /// <summary>What the farm does next.</summary>
    public void ShowPlan(string title, string time, bool soon)
    {
        _stopped = false;
        _title.Text = title;
        _time.Text = time;
        _time.Foreground = soon ? Warning : OverlayTheme.Ink;
        _frame.BorderBrush = soon ? Warning : OverlayTheme.Brown;
        _note.Text = soon ? "Using Roblox now or very soon" : "Roblox then comes to the front";
        StayOnTop();
    }

    /// <summary>The farm gave up: this stays until right-clicked.</summary>
    public void ShowStopped(string why)
    {
        _stopped = true;
        _title.Text = "Day farm";
        _time.Text = "Stopped";
        _time.Foreground = Warning;
        _frame.BorderBrush = Warning;
        _note.Text = why + " (right-click to close)";
    }

    /// <summary>Lets clicks fall through to what is under it.</summary>
    public void ClickThrough(bool through)
    {
        if (_handle != IntPtr.Zero) SetStyle(through);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        SetStyle(false);
        Place();
    }

    private void SetStyle(bool through)
    {
        const int ExStyle = -20;
        const long Transparent = 0x20, ToolWindow = 0x80, Layered = 0x80000, NoActivate = 0x08000000;
        var style = Native.GetWindowLongPtr(_handle, ExStyle).ToInt64() | ToolWindow | Layered | NoActivate;
        Native.SetWindowLongPtr(_handle, ExStyle, new IntPtr(through ? style | Transparent : style & ~Transparent));
    }

    // Where it was left, if that is still on a screen; otherwise the top middle of the main one.
    private void Place()
    {
        const int VirtualLeft = 76, VirtualTop = 77, VirtualWidth = 78, VirtualHeight = 79, PrimaryWidth = 0;
        int left = Native.GetSystemMetrics(VirtualLeft), top = Native.GetSystemMetrics(VirtualTop);
        var onScreen = _settings.TimerX is { } x && _settings.TimerY is { } y
                       && x >= left - 100 && x < left + Native.GetSystemMetrics(VirtualWidth) - 40
                       && y >= top && y < top + Native.GetSystemMetrics(VirtualHeight) - 20;
        var width = (int)(Wide * _size * VisualTreeHelper.GetDpi(this).DpiScaleX);
        MoveTo(onScreen ? _settings.TimerX!.Value : (Native.GetSystemMetrics(PrimaryWidth) - width) / 2,
            onScreen ? _settings.TimerY!.Value : 8);
    }

    private void Grab(object sender, MouseButtonEventArgs e)
    {
        if (!Native.GetCursorPos(out var at) || !Native.GetWindowRect(_handle, out var rect)) return;
        _grabbed = new Native.Point { X = at.X - rect.Left, Y = at.Y - rect.Top };
        CaptureMouse();
    }

    private void Drag(object sender, MouseEventArgs e)
    {
        if (!IsMouseCaptured || !Native.GetCursorPos(out var at)) return;
        var (x, y) = (at.X - _grabbed.X, at.Y - _grabbed.Y);
        MoveTo(x, y);
        (_settings.TimerX, _settings.TimerY) = (x, y);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _save();
    }

    private void MoveTo(int x, int y)
    {
        const uint KeepSize = 0x1, NoActivate = 0x10;
        Native.SetWindowPos(_handle, new IntPtr(-1) /* topmost */, x, y, 0, 0, KeepSize | NoActivate);
    }

    private void StayOnTop()
    {
        const uint KeepSize = 0x1, KeepPlace = 0x2, NoActivate = 0x10;
        if (_handle != IntPtr.Zero)
            Native.SetWindowPos(_handle, new IntPtr(-1), 0, 0, 0, 0, KeepSize | KeepPlace | NoActivate);
    }

    private static TextBlock Line(double size) => new()
    {
        FontFamily = OverlayTheme.Font.FontFamily, FontWeight = FontWeights.Bold, FontSize = size,
        Foreground = OverlayTheme.Ink, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
    };
}
