using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;

/// <summary>Hotbars with only one to three items, with one of them selected (drawn larger, tab and all).</summary>
static class SparseTests
{
    static BitmapSource Strip(BitmapSource shot, int[] keys, int selected, double factor, double bob)
    {
        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var c = v.RenderOpen())
        {
            c.DrawRectangle(Brushes.DarkOliveGreen, null, new Rect(0, 0, 1920, 270));
            var startX = 960 - keys.Length * 36;
            for (var n = 0; n < keys.Length; n++)
            {
                var column = new CroppedBitmap(shot, new Int32Rect(3 + keys[n] * 72, 0, 72, shot.PixelHeight));
                var isSelected = keys[n] == selected;
                var f = isSelected ? factor : 1.0;
                c.PushTransform(new TranslateTransform(0, isSelected ? bob : 0));
                c.PushTransform(new ScaleTransform(f, f, startX + n * 72 + 36, 185 + 45.5));
                c.DrawImage(column, new Rect(startX + n * 72, 185, 72, shot.PixelHeight));
                c.Pop(); c.Pop();
            }
        }
        var r = new RenderTargetBitmap(1920, 270, 96, 96, PixelFormats.Pbgra32);
        r.Render(v); r.Freeze(); return r;
    }

    public static void Run(BitmapSource shot, Action<bool, string> check)
    {
        var sets = new[] { new[] { 0 }, new[] { 5 }, new[] { 0, 5 }, new[] { 0, 1 }, new[] { 2, 7 }, new[] { 0, 10, 11 }, new[] { 3 }, new[] { 7 }, new[] { 9, 11 } };
        foreach (var keys in sets)
        {
            var problems = new List<string>();
            var cases = 0;
            foreach (var selected in keys.Append(-1))
            foreach (var factor in selected < 0 ? new[] { 1.0 } : new[] { 1.06, 1.09, 1.11, 1.13 })
            foreach (var bob in selected < 0 ? new[] { 0.0 } : new[] { -3.0, -1.5, 0.0 })
            {
                cases++;
                var detector = new EquipDetector();
                var found = SlotLocator.Find(Strip(shot, keys, selected, factor, bob));
                var name = $"sel {selected + 1} {factor} bob {bob}";
                if (!found.Slots.Select(s => s.Slot).SequenceEqual(keys))
                {
                    problems.Add($"{name}: read [{string.Join(",", found.Slots.Select(s => s.Slot + 1))}]");
                    continue;
                }
                detector.Observe(found);
                var equip = detector.Observe(found);
                // With nothing selected, "unknown" is fine; a selected slot should be seen.
                if (selected >= 0 && equip != new Equip(true, selected)) problems.Add($"{name}: equipped {(equip.Known ? (equip.Slot + 1).ToString() : "unknown")}");
                if (selected < 0 && equip.Known && equip.Slot is not null) problems.Add($"{name}: false equip {equip.Slot + 1}");
            }
            check(problems.Count == 0, $"sparse [{string.Join(",", keys.Select(k => k + 1))}]: {cases - problems.Count}/{cases} ok  {string.Join("; ", problems.Take(4))}");
        }
    }
}
