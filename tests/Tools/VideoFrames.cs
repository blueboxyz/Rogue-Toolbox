using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;

/// <summary>Pulls still frames out of a screen recording with Windows' own media tools.</summary>
static class VideoFrames
{
    public static async Task Run(string path, string outFolder, string spec)
    {
        var file = await StorageFile.GetFileFromPathAsync(path);
        var clip = await MediaClip.CreateFromFileAsync(file);
        var video = clip.GetVideoEncodingProperties();
        var composition = new MediaComposition();
        composition.Clips.Add(clip);
        Console.WriteLine($"video: {video.Width}x{video.Height}, {clip.OriginalDuration.TotalSeconds:0.0}s, {video.FrameRate.Numerator / (double)Math.Max(1, video.FrameRate.Denominator):0} fps");
        Directory.CreateDirectory(outFolder);

        // spec: "from,to,count"
        var parts = spec.Split(',').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var (from, to, count) = (parts[0], Math.Min(parts[1], clip.OriginalDuration.TotalSeconds - 0.05), (int)parts[2]);
        for (var i = 0; i < count; i++)
        {
            var at = TimeSpan.FromSeconds(count == 1 ? from : from + (to - from) * i / (count - 1));
            using var stream = await composition.GetThumbnailAsync(at, (int)video.Width, (int)video.Height, VideoFramePrecision.NearestFrame);
            var memory = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(memory);
            memory.Position = 0;
            var frame = BitmapDecoder.Create(memory, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(frame));
            using var output = File.Create(Path.Combine(outFolder, $"f{i:000}_{at.TotalSeconds:00.00}.png"));
            encoder.Save(output);
        }
        Console.WriteLine($"video: saved {count} frames");
    }

    /// <summary>One picture with the same crop of every frame stacked, labelled with its time.</summary>
    public static void Sheet(string folder, Int32Rect crop, int columns, double zoom, string output)
    {
        var files = Directory.GetFiles(folder, "f*.png").Order().ToArray();
        double w = crop.Width * zoom, h = crop.Height * zoom;
        var rows = (files.Length + columns - 1) / columns;
        var visual = new DrawingVisual();
        using (var c = visual.RenderOpen())
            for (var i = 0; i < files.Length; i++)
            {
                var image = new BitmapImage(new Uri(files[i]));
                var area = new Int32Rect(crop.X, crop.Y, Math.Min(crop.Width, image.PixelWidth - crop.X), Math.Min(crop.Height, image.PixelHeight - crop.Y));
                var at = new Rect((i % columns) * (w + 4), (i / columns) * (h + 18), w, h);
                c.DrawImage(new CroppedBitmap(image, area), at);
                var label = Path.GetFileNameWithoutExtension(files[i]).Split('_')[1];
                c.DrawText(new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 12, Brushes.White, 1), new Point(at.X, at.Bottom));
            }
        var bitmap = new RenderTargetBitmap((int)(columns * (w + 4)), (int)(rows * (h + 18)), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(output);
        encoder.Save(stream);
    }
}
