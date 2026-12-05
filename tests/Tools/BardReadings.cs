using System.IO;
using System.Windows.Media.Imaging;
using RogueToolbox;

/// <summary>Runs the bard note finder over frames pulled from a recording, or prints a line of pixels.</summary>
static class BardReadings
{
    // Tests bard <folder of frames>            Tests bard <png> <x,y,dx,dy,count>
    public static void Run(string path, string? line)
    {
        if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && line == "glides")
        {
            DrawGlides(path);
            return;
        }
        if (line is not null)
        {
            using var picture = Load(path);
            var p = line.Split(',').Select(int.Parse).ToArray();
            var text = new System.Text.StringBuilder();
            for (var i = 0; i < p[4]; i++)
            {
                int x = p[0] + p[2] * i, y = p[1] + p[3] * i, at = y * picture.Stride + x * 4;
                text.Append($"{x},{y}:{picture.Bytes[at + 2]}/{picture.Bytes[at + 1]}/{picture.Bytes[at]}  ");
            }
            Console.WriteLine(text);
            return;
        }
        var timer = new BardTimer();
        foreach (var file in Directory.GetFiles(path, "f*.png").Order())
        {
            using var picture = Load(file);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var notes = BardNoteFinder.Find(picture);
            var ms = clock.Elapsed.TotalMilliseconds;
            var seconds = Path.GetFileNameWithoutExtension(file).Split('_')[1].Replace(',', '.');
            Console.WriteLine($"{seconds} {ms,5:0.0}ms " + string.Join("  ", notes.Select(n =>
                $"({n.X:0},{n.Y:0}) in {n.Inner:0.0} out {n.Outer:0.0} ring {(n.Approach is { } a ? a.ToString("0.0") : "-")}")));
            var now = TimeSpan.FromSeconds(double.Parse(seconds, System.Globalization.CultureInfo.InvariantCulture));
            timer.Saw(now, notes);
            foreach (var (x, y) in timer.Take(now)) Console.WriteLine($"   CLICK at {seconds}: ({x:0},{y:0})");
        }
    }

    // Tests bard <out.png> glides: a chain of humanised glides between made-up notes, a dot per mouse step
    // (dots far apart: moving fast; blue ease-out, dark red overshoot), a ring where each click lands.
    private static void DrawGlides(string file)
    {
        var human = new BardHumaniser(new Random(5));
        var notes = new[] { (560.0, 490.0), (600, 503), (1071, 511), (484, 457), (771, 372), (578, 321), (732, 545), (974, 495), (576, 378), (1300, 700), (1360, 690) };
        var visual = new System.Windows.Media.DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(157, 167, 94)), null, new System.Windows.Rect(0, 0, 1600, 900));
            var dot = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(20, 20, 20));
            var rim = new System.Windows.Media.Pen(System.Windows.Media.Brushes.Black, 6);
            var (x, y) = (300.0, 800.0);
            foreach (var (nx, ny) in notes)
            {
                dc.DrawEllipse(System.Windows.Media.Brushes.WhiteSmoke, rim, new System.Windows.Point(nx, ny), 47, 47);
                var spot = human.Spot(new BardNote(nx, ny, 42, 51, null));
                var glide = human.GlideMs(x, y, spot.X, spot.Y, 84);
                var style = human.PickGlide(Math.Sqrt((spot.X - x) * (spot.X - x) + (spot.Y - y) * (spot.Y - y)));
                var colour = style switch
                {
                    BardGlide.EaseOut => System.Windows.Media.Brushes.Navy,
                    BardGlide.Overshoot => System.Windows.Media.Brushes.DarkRed,
                    _ => dot,
                };
                foreach (var (_, px, py) in human.Path(x, y, spot.X, spot.Y, glide, style))
                    dc.DrawEllipse(colour, null, new System.Windows.Point(px, py), 2.2, 2.2);
                dc.DrawEllipse(null, new System.Windows.Media.Pen(System.Windows.Media.Brushes.Red, 2), new System.Windows.Point(spot.X, spot.Y), 6, 6);
                (x, y) = spot;
            }
        }
        var bitmap = new RenderTargetBitmap(1600, 900, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(file);
        encoder.Save(output);
    }

    private static Picture Load(string file)
    {
        var image = new PngBitmapDecoder(new Uri(Path.GetFullPath(file)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        return Picture.From(image);
    }
}
