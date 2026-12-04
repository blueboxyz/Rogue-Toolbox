using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>
/// What the repeated work costs on a made-up 1920x1080 game: Tests.exe bench &lt;project folder&gt;.
/// "cpu" counts every core, so it can be more than the time taken.
/// </summary>
static class Benchmark
{
    public static void Run()
    {
        var db = Database();
        var shot = new BitmapImage(new Uri(Picture("1.png")));

        // The picture as capture delivers it: plain pixels, 32 bits each.
        static BitmapSource Draw(int width, int height, Action<DrawingContext> more)
        {
            var visual = new DrawingVisual();
            using (var c = visual.RenderOpen())
            {
                c.DrawRectangle(new LinearGradientBrush(Colors.DarkOliveGreen, Colors.SlateGray, 30), null, new Rect(0, 0, width, height));
                more(c);
            }
            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);
            var pixels = new byte[width * height * 4];
            target.CopyPixels(pixels, width * 4, 0);
            var plain = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
            plain.Freeze();
            return plain;
        }

        var strip = Draw(1920, 130, c => c.DrawImage(shot, new Rect(525, 35, shot.PixelWidth, shot.PixelHeight)));
        var panel = Draw(960, 540, _ => { });
        var left = Draw(768, 1080, _ => { });
        var located = SlotLocator.Find(strip);
        Console.WriteLine($"  hotbar picture: {located.Slots.Count} slots");

        var cache = new SlotTextCache();
        foreach (var (_, rect, _) in located.Slots) cache.ReadAsync(strip, rect, _ => true).Wait(0);

        var profile = MakeProfile("Sword", "Charged Blow", "Action Surge", "Thunder Charge", "White Fire Charge",
            "Flame Charge", "Gelidus", "Ice Charge", "Ignis", "Pommel Strike", "Viribus", "Hyper Body");
        var tracker = new CooldownTracker(db);
        tracker.PressSlot(11);
        tracker.LeftClick(profile, TimeSpan.Zero);
        var slots = HotbarScanner.SlotRects(new BarLayout(), 1920, 1080);
        string[] keys = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "="];

        // A picture made the way window capture makes one: from the graphics card's memory.
        var card = System.Runtime.InteropServices.Marshal.AllocHGlobal(1920 * 270 * 4);
        BitmapSource Captured(int height)
        {
            var b = BitmapSource.Create(1920, height, 96, 96, PixelFormats.Bgr32, null, card, 1920 * 4 * height, 1920 * 4);
            b.Freeze();
            return b;
        }
        RogueToolbox.Picture Copied(int height)
        {
            var p = new RogueToolbox.Picture(1920, height);
            System.Runtime.InteropServices.Marshal.Copy(card, p.Bytes, 0, 1920 * 4 * height);
            return p;
        }
        Time("old: WPF picture 1920x270", 300, () => Captured(270));
        Time("new: picture 1920x270", 300, () => Copied(270).Dispose());
        var stripPicture = RogueToolbox.Picture.From(strip);
        Time("new: picture + find hotbar", 300, () =>
        {
            using var p = Copied(130);
            SlotLocator.Find(stripPicture);
        });
        Time("find the hotbar", 300, () => SlotLocator.Find(stripPicture));
        Time("compare 12 slot pictures", 300, () =>
        {
            foreach (var (_, rect, _) in located.Slots) cache.TryGet(stripPicture, rect, out _);
        });
        using var panelPicture = RogueToolbox.Picture.From(panel);
        using var leftPicture = RogueToolbox.Picture.From(left);
        Time("look for the inventory", 100, () => InventoryFinder.Find(panelPicture));
        Time("look for the mana bar", 50, () => ManaBarFinder.Find(leftPicture, 1080));
        Time("lay out the overlay", 2000, () => OverlayBoxes.Build(slots, keys, profile, tracker, TimeSpan.FromSeconds(20), false));
    }

    private static void Time(string name, int times, Action work)
    {
        // Run it, give the runtime time to compile it properly, then run it again before measuring.
        for (var i = 0; i < 50; i++) work();
        Thread.Sleep(500);
        for (var i = 0; i < 50; i++) work();
        using var process = Process.GetCurrentProcess();
        var cpuBefore = process.TotalProcessorTime;
        var memoryBefore = GC.GetTotalAllocatedBytes(precise: true);
        int gen0 = GC.CollectionCount(0), gen2 = GC.CollectionCount(2);
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < times; i++) work();
        var elapsed = watch.Elapsed.TotalMilliseconds;
        process.Refresh();
        var cpu = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds;
        var memory = GC.GetTotalAllocatedBytes(precise: true) - memoryBefore;
        Console.WriteLine($"  {name,-26} {elapsed / times,7:0.000} ms   cpu {cpu / times,7:0.000} ms   {memory / times / 1024.0,8:0} KB" +
                          $"   GCs {GC.CollectionCount(0) - gen0} ({GC.CollectionCount(2) - gen2} full)");
    }
}
