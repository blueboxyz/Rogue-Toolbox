using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>The health bar in frames of a 1920x1072 recording, where it was full.</summary>
static class HealthTests
{
    public static void Run()
    {
        foreach (var name in new[] { "menu1.png", "menu2.png" })
        {
            var full = new BitmapImage(new Uri(Picture(name)));
            var game = new CroppedBitmap(full, HealthBarFinder.SearchArea(full.PixelWidth, full.PixelHeight));
            var found = HealthBarFinder.Find(game);
            Check(found is { Percent: 100 } && Math.Abs(found.Inside.Width - 402) <= 4, $"health bar in {name}: {found?.ToString() ?? "not found"}");
        }
    }
}
