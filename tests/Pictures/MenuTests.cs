using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>Finding the Menu button in frames of a 1920x1072 recording, cut down and resized.</summary>
static class MenuTests
{
    private const int ButtonFromRight = 321, ButtonFromTop = 77;   // its centre in those frames

    public static async Task Run()
    {
        foreach (var name in new[] { "menu1.png", "menu2.png" })
        {
            var full = new BitmapImage(new Uri(Picture(name)));
            // The button is drawn at the same pixel size whatever the window: cut the window down, then also scale.
            foreach (var (width, height, zoom) in new[] { (1920, 1072, 1.0), (1280, 720, 1.0), (800, 600, 1.0), (1920, 1072, 0.75), (1920, 1072, 2.0) })
            {
                BitmapSource game = new CroppedBitmap(full, new Int32Rect(full.PixelWidth - width, 0, width, height));
                if (zoom != 1) game = new TransformedBitmap(game, new ScaleTransform(zoom, zoom));
                var corner = MenuButtonFinder.Corner(game.PixelWidth, game.PixelHeight);
                var found = await MenuButtonFinder.FindAsync(new CroppedBitmap(game, corner));
                var ok = found is { } r
                         && Math.Abs(game.PixelWidth - (r.X + corner.X + r.Width / 2) - ButtonFromRight * zoom) < 15 * zoom
                         && Math.Abs(r.Y + corner.Y + r.Height / 2 - ButtonFromTop * zoom) < 10 * zoom;
                Check(ok, $"menu button in {name} at {game.PixelWidth}x{game.PixelHeight}: {found?.ToString() ?? "not found"}");
            }
        }
    }
}
