using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace RogueToolbox;

/// <summary>
/// The potion maker's instructions, over the game in the overlay's style. Clicks go through it, as what you
/// are asked to click may be behind it, and it keeps one size while up.
/// </summary>
public class PotionBannerWindow : Window
{
    private const double Wide = 420, High = 96;
    private static readonly Brush Warning = OverlayTheme.Solid(0xFF, 0xA0, 0x28, 0x23);

    private readonly Border _frame;
    private readonly TextBlock _title = Line(13), _text = Line(20), _note = Line(11);
    private IntPtr _handle;

    public PotionBannerWindow()
    {
        Title = "Rogue Toolbox potion maker";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        IsHitTestVisible = false;
        Width = Wide;
        Height = High;
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        lines.Children.Add(_title);
        lines.Children.Add(_text);
        lines.Children.Add(_note);
        Content = _frame = new Border
        {
            Background = OverlayTheme.Parchment, BorderBrush = OverlayTheme.Brown, BorderThickness = new Thickness(3),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 2, 8, 3), Child = lines,
        };
    }

    private double _size = 1;

    /// <summary>Your chosen size; 1 is as usual. Set before it is placed.</summary>
    public void Resize(double size)
    {
        if (size == _size) return;
        _size = size;
        (Width, Height) = (Wide * size, High * size);
        _frame.LayoutTransform = new ScaleTransform(size, size);
    }

    public string Says => $"{_title.Text} | {_text.Text} | {_note.Text}";

    public void Say(PotionPrompt prompt)
    {
        _title.Text = prompt.Title;
        _text.Text = prompt.Text;
        _note.Text = prompt.Note;
        // A long reason must still fit.
        _text.FontSize = prompt.Text.Length > 36 ? 13 : 20;
        _text.Foreground = prompt.Bad ? Warning : OverlayTheme.Ink;
        _frame.BorderBrush = prompt.Bad ? Warning : OverlayTheme.Brown;
    }

    /// <summary>Puts it at the top middle of the game, a little way down.</summary>
    public void PlaceOver(Int32Rect game)
    {
        if (_handle == IntPtr.Zero) return;
        const uint NoActivate = 0x10;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX * _size;
        int width = (int)(Wide * scale), height = (int)(High * scale);
        Native.SetWindowPos(_handle, new IntPtr(-1) /* topmost */, game.X + (game.Width - width) / 2,
            game.Y + game.Height / 10, width, height, NoActivate);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const int ExStyle = -20;
        const long Transparent = 0x20, ToolWindow = 0x80, Layered = 0x80000, NoActivate = 0x08000000;
        _handle = new WindowInteropHelper(this).Handle;
        var style = Native.GetWindowLongPtr(_handle, ExStyle).ToInt64();
        Native.SetWindowLongPtr(_handle, ExStyle, new IntPtr(style | Transparent | ToolWindow | Layered | NoActivate));
    }

    private static TextBlock Line(double size) => new()
    {
        FontFamily = OverlayTheme.Font.FontFamily, FontWeight = FontWeights.Bold, FontSize = size,
        Foreground = OverlayTheme.Ink, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
    };
}
