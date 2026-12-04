using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RogueToolbox;
using static Support;

/// <summary>The screen copy (used when the game window can't be captured) reads real pixels, the right way up.</summary>
static class CaptureTests
{
    public static async Task Run()
    {
        var panel = new StackPanel();
        panel.Children.Add(new Border { Height = 30, Background = Brushes.Red });
        panel.Children.Add(new Border { Height = 30, Background = Brushes.Blue });
        var window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true,
            ShowActivated = false, Left = 40, Top = 40, Width = 80, Height = 60, Content = panel,
        };
        window.Show();
        try
        {
            await Task.Delay(400);   // drawn and composed by Windows
            var corner = window.PointToScreen(new Point(0, 0));
            int x = (int)corner.X, y = (int)corner.Y;
            var scale = PresentationSource.FromVisual(window)!.CompositionTarget!.TransformToDevice.M11;
            var height = (int)(60 * scale);
            using var picture = ScreenCapture.Capture(new Int32Rect(x, y, (int)(80 * scale), height));
            (byte R, byte G, byte B) At(int row) => (picture.Bytes[row * picture.Stride + 10 * 4 + 2],
                picture.Bytes[row * picture.Stride + 10 * 4 + 1], picture.Bytes[row * picture.Stride + 10 * 4]);
            var top = At(height / 4);
            var bottom = At(height * 3 / 4);
            Check("screen copy: red on top, blue below", top == (255, 0, 0) && bottom == (0, 0, 255), $"top {top}, bottom {bottom}");

            // Window capture, as of a Roblox window that isn't in front: its first frame takes a moment.
            var handle = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            using var capture = new GameCapture(handle);
            var area = new Int32Rect(x, y, (int)(80 * scale), height);
            Picture? captured = null;
            for (var i = 0; i < 40 && captured is null; i++)
            {
                captured = capture.Capture(area, new Int32Rect(0, 0, area.Width, area.Height));
                if (captured is null) await Task.Delay(50);
            }
            using (captured)
            {
                if (captured is null) Check(false, "window capture gave no picture");
                else
                {
                    (byte R, byte G, byte B) Pixel(int row) => (captured.Bytes[row * captured.Stride + 10 * 4 + 2],
                        captured.Bytes[row * captured.Stride + 10 * 4 + 1], captured.Bytes[row * captured.Stride + 10 * 4]);
                    Check("window capture: red on top, blue below", Pixel(height / 4) == (255, 0, 0) && Pixel(height * 3 / 4) == (0, 0, 255),
                        $"top {Pixel(height / 4)}, bottom {Pixel(height * 3 / 4)}");
                }
            }
        }
        finally
        {
            window.Close();
        }
    }
}
