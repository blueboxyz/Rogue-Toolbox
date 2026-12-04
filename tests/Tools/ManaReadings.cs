using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using RogueToolbox;

/// <summary>Finds and reads the mana bar in each frame of a folder (from "frames"), to check the reader on real video.</summary>
static class ManaReadings
{
    /// <param name="inside">"x,y,w,h" of the bar's inside, for video whose colours the finder doesn't know.</param>
    public static void Run(string folder, string? inside = null)
    {
        var given = inside?.Split(',').Select(int.Parse).ToArray() is [var x, var y, var w, var h] ? new ManaBar(new Int32Rect(x, y, w, h)) : null;
        foreach (var file in Directory.GetFiles(folder, "f*.png").Order())
        {
            var frame = new BitmapImage(new Uri(file));
            var left = new CroppedBitmap(frame, new Int32Rect(0, 0, (int)(frame.PixelWidth * 0.4), frame.PixelHeight));
            var bar = given ?? ManaBarFinder.Find(left, frame.PixelHeight);
            var level = bar is null ? (double?)null : ManaLevelReader.Read(new CroppedBitmap(frame, bar.Inside));
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)}  {(bar is null ? "no bar" : $"bar {bar.Inside.X},{bar.Inside.Y} {bar.Inside.Width}x{bar.Inside.Height}")}  {level:0.0}");
        }
    }
}
