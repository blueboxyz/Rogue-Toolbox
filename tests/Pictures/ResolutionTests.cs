using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;

static class ResolutionTests
{
    static readonly string[] Names = ["Sword", "Charged Blow", "Action Surge", "Thunder Charge", "White Fire Charge", "Flame Charge",
        "Gelidus", "Ice Charge", "Ignis", "Pommel Strike", "Viribus", "Hyper Body"];

    /// <summary>The bottom of a game window of the given size, with the interface drawn at "ui" times its 1080p size.</summary>
    static BitmapSource Strip(BitmapSource shot, int width, int height, double ui, int[] keys, int selected = -1)
    {
        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.DarkOliveGreen, null, new Rect(0, 0, width, height));
            var startX = width / 2.0 - keys.Length * 36 * ui;
            var top = height - 85 * ui;       // the screenshot's top edge sits this far above the bottom
            for (var n = 0; n < keys.Length; n++)
            {
                var column = new CroppedBitmap(shot, new Int32Rect(3 + keys[n] * 72, 0, 72, shot.PixelHeight));
                var factor = keys[n] == selected ? 1.1 : 1.0;
                c.PushTransform(new ScaleTransform(factor, factor, startX + (n * 72 + 36) * ui, top + 45.5 * ui));
                c.DrawImage(column, new Rect(startX + n * 72 * ui, top, 72 * ui, shot.PixelHeight * ui));
                c.Pop();
            }
        }
        var r = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        r.Render(v); r.Freeze(); return r;
    }

    static int StripHeight(int gameHeight)
    {
        var type = typeof(CooldownTracker).Assembly.GetType("RogueToolbox.HotbarScanService")!;
        var method = type.GetMethod("StripHeight", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        return method is null ? Math.Min(160, gameHeight) : (int)method.Invoke(null, [gameHeight])!;
    }

    public static async Task Run(BitmapSource shot, MoveDatabase db, Action<bool, string> check)
    {
        var sizes = new (int W, int H, double Ui)[]
        {
            (1280, 720, 1.0), (1366, 768, 1.0), (1600, 900, 1.0), (1920, 1057, 1.0), (1920, 1080, 1.0), (2560, 1440, 1.0), (3840, 2160, 1.0),
            (1280, 720, 0.75), (1920, 1080, 0.85), (1920, 1080, 1.25), (1920, 1080, 1.5), (2560, 1440, 1.5), (2560, 1440, 1.75), (3840, 2160, 2.0),
        };
        var all = Enumerable.Range(0, 12).ToArray();
        foreach (var (w, h, ui) in sizes)
        {
            var strip = StripHeight(h);
            var problems = new List<string>();

            var full = SlotLocator.Find(Strip(shot, w, strip, ui, all));
            if (!full.Slots.Select(s => s.Slot).SequenceEqual(all) || !full.Complete)
                problems.Add($"located {string.Join(",", full.Slots.Select(s => s.Slot + 1))}");
            else
            {
                var image = Strip(shot, w, strip, ui, all);
                var cache = new SlotTextCache(); var profile = new Profile();
                var candidates = MoveMatcher.Candidates(profile, db);
                var texts = new Dictionary<int, string>();
                foreach (var s in full.Slots) texts[s.Slot] = await cache.ReadAsync(image, s.Rect, t => MoveMatcher.Match(t, candidates) is not null);
                var wrong = all.Where(i => MoveMatcher.Match(texts[i], candidates)?.Name != Names[i]).ToList();
                if (wrong.Count > 0) problems.Add("misread " + string.Join(" ", wrong.Select(i => $"{i + 1}:\"{texts[i]}\"")));
                if (full.Slots.Any(s => Math.Abs(s.Rect.Width - 54 * ui) > 3 + ui)) problems.Add($"slot width {full.Slots[0].Rect.Width}");
            }

            foreach (var keys in new[] { new[] { 0, 1, 4 }, new[] { 7 } })
            {
                var found = SlotLocator.Find(Strip(shot, w, strip, ui, keys));
                if (!found.Slots.Select(s => s.Slot).SequenceEqual(keys)) problems.Add($"partial {string.Join(",", keys.Select(k => k + 1))} gave {string.Join(",", found.Slots.Select(s => s.Slot + 1))}");
            }

            var detector = new EquipDetector();
            foreach (var key in new[] { 0, 5, 11 })
            {
                var located = SlotLocator.Find(Strip(shot, w, strip, ui, all, key));
                detector.Observe(located);
                var equip = detector.Observe(located);
                if (equip != new Equip(true, key)) problems.Add($"selected {key + 1} -> {(equip.Known ? equip.Slot + 1 : null)?.ToString() ?? "unknown"}");
            }

            // Mana bar at the same interface size
            var v = new DrawingVisual();
            var barHeight = (int)(340 * ui);
            var barTop = h - (int)(190 * ui) - barHeight;
            using (var c = v.RenderOpen())
            {
                c.DrawRectangle(Brushes.DarkOliveGreen, null, new Rect(0, 0, w * 0.4, h));
                var orange = new SolidColorBrush(Color.FromRgb(230, 171, 113));
                c.DrawRectangle(orange, null, new Rect(Math.Round(19 * ui), barTop, Math.Max(2, Math.Round(2 * ui)), barHeight));
                c.DrawRectangle(orange, null, new Rect(Math.Round(19 * ui) + Math.Max(2, Math.Round(2 * ui)) + Math.Round(30 * ui), barTop, Math.Max(2, Math.Round(2 * ui)), barHeight));
            }
            var left = new RenderTargetBitmap((int)(w * 0.4), h, 96, 96, PixelFormats.Pbgra32);
            left.Render(v);
            var bar = ManaBarFinder.Find(left, h);
            if (bar is null || Math.Abs(bar.Inside.Height - barHeight) > 3 || Math.Abs(bar.Inside.Width - 30 * ui) > 3) problems.Add($"mana bar {bar?.Inside.ToString() ?? "not found"}");

            check(problems.Count == 0, $"res {w}x{h} ui {ui}: " + (problems.Count == 0 ? "ok" : string.Join("; ", problems)));
        }
    }
}
