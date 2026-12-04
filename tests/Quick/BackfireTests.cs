using RogueToolbox;
using static Support;

/// <summary>Anti backfire's rules. Nothing is pressed or kept for real.</summary>
static class BackfireTests
{
    public static void Run()
    {
        var db = Database();
        var gelidus = db.Find("Gelidus");   // cast 80-95, snap 80-100
        Check("well below the range would backfire", AntiBackfire.OutOfRange(gelidus, snap: false, 50));
        Check("well above it too", AntiBackfire.OutOfRange(gelidus, snap: false, 98));
        Check("inside it is fine", !AntiBackfire.OutOfRange(gelidus, snap: false, 85));
        Check("just outside the edge goes through", !AntiBackfire.OutOfRange(gelidus, snap: false, 79) && !AntiBackfire.OutOfRange(gelidus, snap: false, 96.5));
        Check("a snap goes by the snap range", !AntiBackfire.OutOfRange(gelidus, snap: true, 99) && AntiBackfire.OutOfRange(gelidus, snap: true, 60));
        Check("kept only when the picture and the trend both say so",
            AntiBackfire.OutOfRange(gelidus, false, 98, 99) && !AntiBackfire.OutOfRange(gelidus, false, 93, 98)
            && !AntiBackfire.OutOfRange(gelidus, false, 76, 81) && AntiBackfire.OutOfRange(gelidus, false, 60, 64));
        Check("no mana reading: goes through", !AntiBackfire.OutOfRange(gelidus, snap: false, null));
        Check("not a spell, or no range known: goes through",
            !AntiBackfire.OutOfRange(null, false, 0) && !AntiBackfire.OutOfRange(new MoveInfo { Name = "Sword" }, false, 0)
            && !AntiBackfire.OutOfRange(new MoveInfo { Name = "New", Spell = true }, false, 0));

        var keeper = new AntiBackfire();
        var asked = 0;
        bool Yes() { asked++; return true; }
        bool No() { asked++; return false; }
        Check("a press that would backfire is kept", keeper.Keep(CastButton.RKey, true, Yes));
        Check("and its repeats, without asking again", keeper.Keep(CastButton.RKey, true, No) && asked == 1);
        Check("and its release", keeper.Keep(CastButton.RKey, false, No));
        asked = 0;
        Check("a press that is fine goes through", !keeper.Keep(CastButton.RKey, true, No));
        Check("its repeats too, even if the mana changes meanwhile", !keeper.Keep(CastButton.RKey, true, Yes) && asked == 1);
        Check("and its release", !keeper.Keep(CastButton.RKey, false, Yes));
        Check("a release never asked about goes through", !keeper.Keep(CastButton.Left, false, Yes));
        keeper.Keep(CastButton.Left, true, Yes);
        Check("each button decides for itself", !keeper.Keep(CastButton.Right, true, No) && keeper.Keep(CastButton.Left, false, No));

        var at = TimeSpan.FromSeconds(10);
        var tracker = new CooldownTracker(db);
        var hotbar = MakeProfile("Gelidus");
        tracker.PressSlot(0, at);
        Check("a click with a spell in hand casts", tracker.LeftClickWouldCast(at) && tracker.SnapReady(hotbar, at));
        tracker.RightClick(hotbar, at);
        Check("with a snap running a click only ends it", !tracker.LeftClickWouldCast(at) && !tracker.SnapReady(hotbar, at));
        tracker.LeftClick(hotbar, at);
        Check("once ended, left clicks cast again", tracker.LeftClickWouldCast(at));

        Clicks();
        Drain();
        Check("anti backfire starts switched off", new MacroStore().Backfire is { Enabled: false, Snaps: true });
    }

    // The driver's strokes: only the button states the answer holds back are taken out.
    private static void Clicks()
    {
        const ushort leftDown = 0x001, leftUp = 0x002, rightDown = 0x004, rightUp = 0x008, wheel = 0x400;
        var asked = new List<(bool, bool)>();
        bool KeepRight(bool right, bool down) { asked.Add((right, down)); return right; }
        var rest = ClickFilter.Split(rightDown, KeepRight, out var kept);
        Check("a held-back press is taken out", rest == 0 && kept == rightDown);
        rest = ClickFilter.Split(leftDown, KeepRight, out kept);
        Check("one let through stays", rest == leftDown && kept == 0);
        asked.Clear();
        rest = ClickFilter.Split(leftUp | rightUp | wheel, KeepRight, out kept);
        Check("in a stroke with several, only the held-back one goes", rest == (leftUp | wheel) && kept == rightUp,
            $"{rest:x} {kept:x}");
        Check("each button is asked about with its own press or release", asked.SequenceEqual([(false, false), (true, false)]),
            string.Join(",", asked));
        Check("a stroke without buttons asks nothing", ClickFilter.Split(wheel, (_, _) => throw new Exception(), out _) == wheel);

        Check("the driver files that come with the app are the expected ones",
            DriverSetup.Genuine("interception.dll", DriverSetup.LibrarySha256) && DriverSetup.Genuine(DriverSetup.Installer, DriverSetup.InstallerSha256));
        Check("a changed or missing one is refused",
            !DriverSetup.Genuine("interception.dll", DriverSetup.InstallerSha256) && !DriverSetup.Genuine("nothing.exe", DriverSetup.InstallerSha256));

        // With the driver installed this reaches it for real, but nothing is held back: Keep always says no.
        using var filter = new ClickFilter { Active = true, Keep = (_, _) => false };
        Check("the filter says whether it can work", Enum.IsDefined(filter.Status), filter.Status.ToString());
        Console.WriteLine($"     click filter: {filter.Status}");
        Thread.Sleep(300);   // long enough for it to switch the driver's filter on, and off again below
    }

    // Readings 30 times a second, from mana(t) with t in seconds, up to the given time.
    private static ManaTrend Readings(Func<double, double> mana, double seconds)
    {
        var trend = new ManaTrend();
        for (var t = 0.0; t <= seconds + 1e-9; t += 1 / 30.0) trend.Add(TimeSpan.FromSeconds(t), mana(t));
        return trend;
    }

    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    private static void Drain()
    {
        // Measured from a recording: charging adds about 60 % a second, letting go of G takes about 28 %.
        var charging = Readings(t => 20 + 60 * t, 1);
        Check("charging: the speed is known", Math.Abs(charging.Speed - 60) < 2, $"{charging.Speed:0.0}");
        Check("a click 60 ms after the last picture is judged by the mana then",
            Math.Abs(charging.At(S(1.06))!.Value - (80 + 3.6)) < 0.5, $"{charging.At(S(1.06)):0.0}");
        Check("but never carried far: the mana may turn any moment",
            Math.Abs(charging.At(S(2))!.Value - (80 + 6)) < 0.5, $"{charging.At(S(2)):0.0}");
        Check("still mana stays as read", Readings(_ => 70, 1).At(S(1.05)) is 70);
        var noisy = Readings(t => t is > 0.9 and < 0.94 ? 10 : 70, 1);
        Check("one misread picture barely moves it", Math.Abs(noisy.At(S(1.05))!.Value - 70) < 8, $"{noisy.At(S(1.05)):0.0}");
        Check("never below 0 or above 100", Readings(t => 99 + t, 1).At(S(1.1)) <= 100 && Readings(t => 1 - t, 1).At(S(1.1)) >= 0);
        Check("no readings: unknown", new ManaTrend().At(S(1)) is null && new ManaTrend().Speed == 0);

        // Read from a recording at 30 frames a second: charging, then letting go of G.
        double[] recorded = [1.5, 5.0, 8.5, 12.0, 17.9, 22.6, 26.1, 30.8, 34.3, 39.0, 43.1, 46.6, 50.7, 55.4, 58.9, 63.6, 70.1, 74.2,
            76.5, 77.1, 76.5, 75.4, 73.6, 71.8, 69.8, 67.7, 66.0, 63.6, 61.9, 58.4, 56.6, 54.3, 52.5, 50.1, 48.4, 46.0, 44.3];
        var replay = new ManaTrend();
        var (worstOld, worstNew) = (0.0, 0.0);
        for (var i = 0; i + 1 < recorded.Length; i++)
        {
            replay.Add(S(i / 30.0), recorded[i]);
            // A click a frame later: the old way used the last reading as it was.
            if (i < 4 || i is >= 15 and <= 23) continue;   // the trend needs a few readings, and can't see a turn coming
            worstOld = Math.Max(worstOld, Math.Abs(recorded[i] - recorded[i + 1]));
            worstNew = Math.Max(worstNew, Math.Abs(replay.At(S((i + 1) / 30.0))!.Value - recorded[i + 1]));
        }
        Check("on a recording, the mana at a click is much closer than the last reading", worstNew < 1.6 && worstNew < worstOld / 2,
            $"worst {worstNew:0.0} % off, was {worstOld:0.0} %");

        // A cast of Ignis goes through at 1 s.
        var watch = new CastWatch();
        Check("nothing going on to begin with", !watch.Going);
        watch.Cast("Ignis", S(1));
        foreach (var t in new[] { 1.1, 2.0, 5.0, 20.0 }) watch.Update(S(t), "Ignis", -6.5);
        Check("going on until something ends it, whatever the mana does", watch.Going);
        watch.Update(S(20.1), "Ignis", 2);
        Check("the mana holding still doesn't end it", watch.Going);
        watch.End();
        Check("the next click (or a hotbar key) ends it", !watch.Going);

        watch.Cast("Ignis", S(30));
        watch.Update(S(30.1), "Ignis", 60);
        Check("the bar catching up right after the cast doesn't end it", watch.Going);
        watch.Update(S(30.5), "Ignis", 60);
        Check("charging again ends it", !watch.Going);

        watch.Cast("Ignis", S(40));
        watch.Update(S(40.2), "Gelidus", 0);
        Check("another spell in hand ends it", !watch.Going);
        watch.Cast("Ignis", S(50));
        watch.Update(S(50.2), null, 0);
        Check("nothing known in hand (the hotbar hidden a moment) doesn't end it", watch.Going);
        watch.Cast("ignis", S(60));
        watch.Update(S(60.2), "Ignis", 0);
        Check("names match whatever their case", watch.Going);
    }
}
