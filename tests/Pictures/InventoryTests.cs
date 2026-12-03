using System.Windows;
using System.Windows.Media.Imaging;
using RogueToolbox;

static class InventoryTests
{
    static string Folder => Support.PictureFolder;

    public static async Task Run(MoveDatabase db, Action<bool, string> check)
    {
        // Equipping from the inventory
        TimeSpan S(double v) => TimeSpan.FromSeconds(v);
        var spell = new Move { Name = "Percutiens" }; var blow = new Move { Name = "Pommel Strike" };
        var profile = new Profile { Moves = [spell, blow] };
        profile.Slots[0] = blow.Id;
        var t = new CooldownTracker(db);
        t.EquipItem(spell.Id, S(0)); t.LeftClick(profile, S(0.3));
        check(t.SlotStatus(spell, S(0.3)) is not null && t.SlotStatus(blow, S(0.3)) is null, "item from the inventory gets its cooldown");
        check(t.EquippedInfo(profile)?.CastMana is not null, "and its mana marks");
        t.ObserveEquipped(null, S(1));
        check(t.EquippedItem == spell.Id, "hotbar showing nothing selected keeps the item");
        t.ObserveEquipped(0, S(2));
        check(t.EquippedItem is null && t.Equipped == 0, "a selected hotbar slot replaces the item");
        t.ObserveInventory(spell.Id, [spell.Id], S(3));
        check(t.EquippedItem == spell.Id && t.Equipped is null, "enlarged card seen on screen equips it");
        t.ObserveInventory(null, [spell.Id], S(4));
        check(t.EmptyHanded, "card back to normal size: unequipped");
        t.EquipItem(spell.Id, S(5)); t.EquipItem(spell.Id, S(6));
        check(t.EmptyHanded, "clicking the card again unequips");
        t.PressSlot(0, S(7)); t.EquipItem(spell.Id, S(8)); t.PressSlot(0, S(9));
        check(t.Equipped == 0 && t.EquippedItem is null, "a hotbar key takes over from an item");

        foreach (var (snapName, seconds) in new[] { ("Percutiens", 10.0), ("Telorum", 5.0) })
        {
            var sp = new Move { Name = snapName }; var other = new Move { Name = "Gate" };
            var pr = new Profile { Moves = [sp, other] }; pr.Slots[0] = sp.Id; pr.Slots[1] = other.Id;
            var tr = new CooldownTracker(db); tr.PressSlot(0, S(0)); tr.RightClick(pr, S(1));
            check(tr.SlotStatus(other, S(1))?.Left.TotalSeconds == seconds, $"snap {snapName} locks all snaps for {seconds}s");
        }
        {
            var armis = new Move { Name = "Armis" }; var gate = new Move { Name = "Gate" }; var manus = new Move { Name = "Manus Dei" };
            var ignis = new Move { Name = "Ignis" };
            var pr = new Profile { Moves = [armis, gate, manus, ignis] };
            for (var i = 0; i < 4; i++) pr.Slots[i] = pr.Moves[i].Id;
            var tr = new CooldownTracker(db); tr.PressSlot(0, S(0)); tr.RightClick(pr, S(1));
            check(tr.SlotStatus(gate, S(1)) is null, "guessing off: unknown snap starts nothing");
            tr.AssumedSnapCooldown = 7; tr.RightClick(pr, S(2));
            check(tr.SlotStatus(gate, S(2)) is { Guess: true, Left.TotalSeconds: 7 }, "guessing on: 7s, marked as a guess");
            tr.Unequip(); tr.PressSlot(3, S(20)); tr.RightClick(pr, S(20));
            check(tr.SlotStatus(gate, S(20)) is { Guess: false, Left.TotalSeconds: 10 }, "a known snap is not marked");
            tr.Unequip(); tr.PressSlot(2, S(40)); tr.RightClick(pr, S(40));
            check(tr.SlotStatus(manus, S(40)) is { Guess: true } && tr.SlotStatus(gate, S(40)) is null, "separate snap guessed on its own");
            armis.Cooldown2 = 4; tr.Unequip(); tr.PressSlot(0, S(60)); tr.RightClick(pr, S(60));
            check(tr.SlotStatus(gate, S(60)) is { Guess: false, Left.TotalSeconds: 4 }, "your own value replaces the guess");
        }
        {
            var st = new SlotSteadier();
            Located L(params (int Slot, int X)[] items) => new(items.Select(i => new LocatedSlot(i.Slot, new Int32Rect(i.X, 1014, 54, 53))).ToList(), true);
            string Keys(Located l) => string.Join(",", l.Slots.Select(x => x.Slot + 1));
            st.Steady(L((0, 897), (5, 969)));
            var odd = st.Steady(L((1, 895), (5, 969)));
            check(Keys(odd) == "1,6" && Keys(st.Steady(L((0, 897), (5, 969)))) == "1,6", "one misread number is ignored");
            var last = "";
            for (var i = 0; i < 6; i++) last = Keys(st.Steady(L((2, 897), (5, 969))));
            check(last == "3,6", $"a lasting change is accepted ({last})");
            check(Keys(st.Steady(L((0, 861), (1, 933), (5, 1005)))) == "1,2,6", "a re-centred bar is taken at once");
            check(Keys(st.Steady(L((1, 861), (0, 933), (5, 1005)))) == "1,2,6", "two numbers swapping never doubles one");
        }
        {
            var sizer = new BoxSizer();
            Int32Rect R(int w, int h, int dy = 0) => new(900 - w / 2, 1040 - h / 2 + dy, w, h);
            // Animating up and down, with the live measurements' jitter
            var sizes = new List<string>();
            foreach (var (w, h) in new[] { (54, 53), (54, 57), (57, 56), (59, 59), (60, 60), (57, 56), (59, 58), (60, 60), (58, 58) })
                sizes.Add($"{sizer.Fit(0, R(w, h), 54, 53).Width}");
            check(sizes.Distinct().Count() <= 3 && sizes.Skip(4).Distinct().Single() == "60", "selected box holds one size: " + string.Join(" ", sizes));
            var back = sizer.Fit(0, R(54, 53), 54, 53);
            check(back == new Int32Rect(873, 1014, 54, 53) || back.Width == 54 && back.Height == 53, "returns to the usual size");
            check(sizer.Fit(1, R(56, 55), 54, 53).Width == 54 && sizer.Fit(1, R(52, 52), 54, 53).Width == 54, "small wobble keeps the usual size");
        }
        {
            var sizer = new BoxSizer();
            sizer.Fit(0, new Int32Rect(894, 1010, 60, 60), 54, 53, 1040);
            // The measurements seen in play, bobbing and wavering, with the other slot's middle at 1040
            var places = new[] { (894, 1010, 60, 60), (894, 1012, 59, 59), (894, 1015, 59, 58), (895, 1007, 57, 62), (894, 1013, 60, 56) }
                .Select(r => sizer.Fit(0, new Int32Rect(r.Item1, r.Item2, r.Item3, r.Item4), 54, 53, 1040)).ToList();
            check(places.Max(r => r.Y) - places.Min(r => r.Y) <= 1 && places.Max(r => r.X) - places.Min(r => r.X) <= 1,
                "selected box stays on the row: " + string.Join(" ", places.Select(r => $"{r.X},{r.Y}")));
        }
        {
            var keys = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
            // The health bar as measured at 1080p, name included
            var health = new Rect(754, 933, 413, 64);
            var covered = new List<string>(); var made = 0;
            foreach (var hotbar in new[] { Enumerable.Range(0, 12).ToArray(), new[] { 0, 5 }, new[] { 0 } })
            foreach (var key in hotbar)
            {
                var perc = new Move { Name = "Percutiens" };
                var pr = new Profile { Moves = [perc] }; pr.Slots[key] = perc.Id;
                var tr = new CooldownTracker(db); tr.PressSlot(key, S(0)); tr.RightClick(pr, S(1)); tr.LeftClick(pr, S(1));
                var rects = new Int32Rect[12];
                var start = 960 - (hotbar.Length * 72 - 18) / 2;
                for (var i = 0; i < hotbar.Length; i++) rects[hotbar[i]] = new Int32Rect(start + i * 72, 1014, 54, 53);
                foreach (var tag in OverlayBoxes.Build(rects, keys, pr, tr, S(1.5), false).Where(b => b.Style is BoxStyle.Tag or BoxStyle.SnapTag))
                {
                    made++;
                    var r = new Rect(tag.Rect.X, tag.Rect.Y, tag.Rect.Width, tag.Rect.Height);
                    if (r.IntersectsWith(health) || r.Bottom > 1003) covered.Add($"slot {key + 1} of {hotbar.Length}: {tag.Rect}");
                }
            }
            check(made > 0 && covered.Count == 0, $"{made} tags, none over the health bar or key numbers {string.Join("; ", covered.Take(3))}");
        }
        InventoryClickResult D(bool card, bool panel, bool right, bool locked) => InventoryClicks.Decide(card, panel, right, locked);
        check(D(false, true, true, true) == InventoryClickResult.Cast && D(true, true, true, true) == InventoryClickResult.Cast,
            "shift lock: right click casts, even over the inventory or a card");
        check(D(false, true, false, true) == InventoryClickResult.Cast, "shift lock: left click between cards casts");
        check(D(true, true, false, false) == InventoryClickResult.Equip && D(true, true, false, true) == InventoryClickResult.Equip, "left click on a card equips");
        check(D(false, true, true, false) == InventoryClickResult.Ignore && D(true, true, true, false) == InventoryClickResult.Ignore
              && D(false, true, false, false) == InventoryClickResult.Ignore, "free cursor: other inventory clicks ignored");
        check(D(false, false, true, false) == InventoryClickResult.Cast, "outside the inventory: normal click");
        foreach (var file in new[] { "5.webp", "6.webp", "7.webp" })
        {
            var shot = new BitmapImage(new Uri(Folder + file));
            var panelType = typeof(CooldownTracker).Assembly.GetType("RogueToolbox.InventoryWatcher")!;
            var panel = (Int32Rect)panelType.GetMethod("Panel")!.Invoke(null, [shot.PixelWidth, shot.PixelHeight, 1.0])!;
            // A frozen copy, like a captured frame.
            var cropped = new CroppedBitmap(shot, panel);
            var buffer = new byte[panel.Width * panel.Height * 4];
            new System.Windows.Media.Imaging.FormatConvertedBitmap(cropped, System.Windows.Media.PixelFormats.Bgra32, null, 0).CopyPixels(buffer, panel.Width * 4, 0);
            var region = BitmapSource.Create(panel.Width, panel.Height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, buffer, panel.Width * 4);
            region.Freeze();
            InventoryFinder.Find(region);
            var repeat = System.Diagnostics.Stopwatch.StartNew();
            for (var n = 0; n < 20; n++) InventoryFinder.Find(region);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var cards = InventoryFinder.Find(region);

            var strip = new CroppedBitmap(shot, new Int32Rect(0, shot.PixelHeight - 270, shot.PixelWidth, 270));
            var hotbar = SlotLocator.Find(strip);

            if (file == "7.webp") { check(cards.Count == 0, "inventory closed: no cards"); continue; }
            check(cards.Count == 29, $"inventory open: all 29 cards ({cards.Count})");

            var selected = cards.Where(x => x.Selected).ToList();
            check(file == "5.webp" ? selected.Count == 1 && selected[0].Rect.X + panel.X is > 835 and < 855 : selected.Count == 0,
                $"equipped card: {string.Join(" ", selected.Select(x => x.Rect))}");
            var cache = new SlotTextCache();
            var candidates = MoveMatcher.Candidates(new Profile(), db);
            var unknown = new List<string>();
            var names = new List<string>();
            foreach (var card in cards.Select(x => x.Rect))
            {
                var text = await cache.ReadAsync(region, card, t => MoveMatcher.Match(t, candidates) is not null);
                var match = MoveMatcher.Match(text, candidates);
                if (match is null) unknown.Add($"\"{text}\""); else names.Add(match.Name);
            }
            check(unknown.Count == 0, $"every card recognised; unknown: {string.Join(" ", unknown)}");
        }
    }
}
