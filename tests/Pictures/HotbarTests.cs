using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>Reading a hotbar screenshot: names, positions, the selected slot.</summary>
static class HotbarTests
{
    public static async Task Run()
    {
    var db = Database();
    TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    Profile Make(params string[] n) => MakeProfile(n);
    var path = Picture("1.png");
    // Scanning
    string[] names = ["Sword", "Charged Blow", "Action Surge", "Thunder Charge", "White Fire Charge", "Flame Charge",
        "Gelidus", "Ice Charge", "Ignis", "Pommel Strike", "Viribus", "Hyper Body"];
    var candidates = MoveMatcher.Candidates(new Profile(), db);
    var shot = new BitmapImage(new Uri(path));
    var visual = new DrawingVisual();
    using (var c = visual.RenderOpen())
    {
        c.DrawRectangle(Brushes.DarkOliveGreen, null, new Rect(0, 0, 1920, 1080));
        c.DrawImage(shot, new Rect(525, 995, shot.PixelWidth, shot.PixelHeight));
    }
    var screen = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
    screen.Render(visual);
    var rects = HotbarScanner.SlotRects(new BarLayout(), 1920, 1080);
    var texts = await HotbarScanner.ReadAsync(screen, rects, text => MoveMatcher.Match(text, candidates) is not null);
    var wrong = Enumerable.Range(0, 12).Where(i => MoveMatcher.Match(texts[i], candidates)?.Name != names[i]).ToList();
    Check(wrong.Count == 0, "all 12 slots read " + string.Join(" ", wrong.Select(i => $"[{i + 1}: {texts[i]}]")));

    // Locating slots by their tabs. "keys" = which of the screenshot's slots are on this made-up hotbar.
    BitmapSource Bar(int[] keys, int white = -1)
    {
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.DarkOliveGreen, null, new Rect(0, 0, 1920, 220));
            var startX = 960 - keys.Length * 36;                      // re-centred like the game does
            for (var n = 0; n < keys.Length; n++)
            {
                var column = new CroppedBitmap(shot, new Int32Rect(3 + keys[n] * 72, 0, 72, shot.PixelHeight));
                c.DrawImage(column, new Rect(startX + n * 72, 135, 72, shot.PixelHeight));
                if (keys[n] == white) c.DrawRectangle(Brushes.White, null, new Rect(startX + n * 72 + 9, 135 + 19, 54, 53));
            }
        }
        var r = new RenderTargetBitmap(1920, 220, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        r.Freeze();
        return r;
    }
    var all = Enumerable.Range(0, 12).ToArray();
    foreach (var keys in new[] { all, new[] { 0, 1, 4 }, new[] { 2 }, new[] { 0, 3, 5, 9, 10, 11 }, new[] { 6, 7, 8 } })
    {
        var found = SlotLocator.Find(Bar(keys));
        Check(found.Slots.Select(s => s.Slot).SequenceEqual(keys) && found.Complete,
            $"hotbar with slots {string.Join(" ", keys.Select(k => k + 1))}: located {string.Join(" ", found.Slots.Select(s => s.Slot + 1))}");
    }
    var withWhite = SlotLocator.Find(Bar([0, 1, 4], white: 1));
    Check(withWhite.Slots.Select(s => s.Slot).SequenceEqual(new[] { 0, 1, 4 }), "a slot that turned white is still located");
    var empty = new RenderTargetBitmap(1920, 220, 96, 96, PixelFormats.Pbgra32);
    Check(SlotLocator.Find(empty).Slots.Count == 0, "no hotbar on an empty screen");

    // Reading, caching and speed
    var cache = new SlotTextCache();
    var live = new Profile();
    async Task<(double Ms, bool Changed)> Look(BitmapSource img, bool certain = true)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var located = SlotLocator.Find(img);
        var list = MoveMatcher.Candidates(live, db);
        var read = new Dictionary<int, string>();
        foreach (var (slot, rect, _) in located.Slots) read[slot] = await cache.ReadAsync(img, rect, x => MoveMatcher.Match(x, list) is not null);
        var changed = HotbarAssigner.Apply(live, read, list, certain);
        return (watch.Elapsed.TotalMilliseconds, changed);
    }
    string?[] Names() => Enumerable.Range(0, 12).Select(i => live.MoveInSlot(i)?.Name).ToArray();
    var full = Bar(all);
    var first = await Look(full);
    Check(Names().SequenceEqual(names), "full hotbar: all 12 recognised " + string.Join("|", Names()));
    var reads = cache.Reads;
    var second = await Look(full);
    Check(cache.Reads == reads && !second.Changed, "unchanged hotbar needs no new OCR");
    await Look(Bar([0, 1, 4]));
    Check(Names()[0] == "Sword" && Names()[1] == "Charged Blow" && Names()[4] == "White Fire Charge" && Names().Count(x => x is not null) == 3,
        "only three slots: the others are emptied");
    Check(cache.Reads == reads, "slots at new positions are recognised from the cache");
    await Look(Bar([0]), certain: false);
    Check(Names()[1] == "Charged Blow", "not certain yet: nothing is emptied");
    Console.WriteLine($"time per look: first {first.Ms:0} ms, repeat {second.Ms:0} ms");

    // A selected slot is drawn larger (its tab with it)
    BitmapSource Selected(int key, double factor)
    {
        var normal = Bar(all);
        var v = new DrawingVisual();
        using (var c = v.RenderOpen())
        {
            c.DrawImage(normal, new Rect(0, 0, 1920, 220));
            var column = new CroppedBitmap(shot, new Int32Rect(3 + key * 72, 0, 72, shot.PixelHeight));
            double cx = 960 - 12 * 36 + key * 72 + 36, cy = 135 + 19 + 26.5;   // centre of the square
            c.PushTransform(new ScaleTransform(factor, factor, cx, cy));
            c.DrawImage(column, new Rect(cx - 36, 135, 72, shot.PixelHeight));
            c.Pop();
        }
        var r = new RenderTargetBitmap(1920, 220, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        r.Freeze();
        return r;
    }
    var plain = SlotLocator.Find(Bar(all)).Slots.ToDictionary(s => s.Slot, s => s.Rect);
    foreach (var factor in new[] { 1.08, 1.15, 1.22 })
    foreach (var key in new[] { 0, 5, 11 })
    {
        var img = Selected(key, factor);
        var found = SlotLocator.Find(img);
        var rect = found.Slots.FirstOrDefault(s => s.Slot == key)?.Rect ?? default;
        var grew = Math.Abs(rect.Width - 54 * factor) <= 3 && Math.Abs(rect.Height - 53 * factor) <= 3;
        var centred = Math.Abs(rect.X + rect.Width / 2.0 - (plain[key].X + plain[key].Width / 2.0)) <= 2;
        var others = found.Slots.Where(s => s.Slot != key).All(s => s.Rect.Width <= 56);
        live = new Profile(); cache.Clear();
        await Look(img);
        Check(found.Slots.Count == 12 && grew && centred && others && Names()[key] == names[key],
            $"slot {key + 1} at {factor}x: {rect.Width}x{rect.Height}, read {Names()[key]}, {found.Slots.Count} slots");
    }

    // Which slot is equipped, judged from sizes
    Equip Twice(EquipDetector d, BitmapSource img) { var l = SlotLocator.Find(img); d.Observe(l); return d.Observe(l); }
    var eq = new EquipDetector();
    Check(!Twice(eq, Bar(all)).Known, "nothing larger yet: unknown, keys are trusted");
    foreach (var factor in new[] { 1.05, 1.08, 1.15 })
    foreach (var key in new[] { 0, 5, 11 })
        Check(Twice(eq, Selected(key, factor)) == new Equip(true, key), $"equipped slot {key + 1} seen at {factor}x");
    Check(Twice(eq, Bar(all)) == new Equip(true, null), "once seen, no larger slot means nothing equipped");
    Check(!Twice(eq, Bar([0, 1, 4], white: 1)).Known, "a white slot: unknown");
    var oneLook = SlotLocator.Find(Selected(3, 1.1));
    Check(!eq.Observe(oneLook).Known, "a single look is not enough");

    var et = new CooldownTracker(db);
    var ep = Make("Pommel Strike", "Action Surge");
    et.PressSlot(0, S(0)); et.ObserveEquipped(null, S(0.05));
    Check(et.Equipped == 0, "screenshot too soon after a key press is ignored");
    et.ObserveEquipped(null, S(0.3)); et.LeftClick(ep, S(0.4));
    Check(et.Equipped is null && et.SlotStatus(ep.MoveInSlot(0)!, S(0.4)) is null, "screen says unequipped: click starts nothing");
    et.ObserveEquipped(1, S(0.5)); et.LeftClick(ep, S(0.6));
    Check(et.SlotStatus(ep.MoveInSlot(1)!, S(0.6)) is not null, "screen says slot 2: its cooldown starts");
    }
}
