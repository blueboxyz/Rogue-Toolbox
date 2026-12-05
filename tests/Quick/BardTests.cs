using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using RogueToolbox;
using static Support;

/// <summary>Auto bard: finding the notes, timing them, and the player clicking a moving note on screen.</summary>
static class BardTests
{
    public static async Task Run()
    {
        Timing();
        Finding();
        Humanising();
        HoldKey();
        // The first window on screen is drawn late for a while, so the run that only watches goes first.
        await Playing(humanise: false, holding: false);
        await Playing(humanise: false, holding: true);
        await Playing(humanise: true, holding: true);
    }

    private sealed class FakeMouse(Point start, Stopwatch clock) : IBardMouse
    {
        public readonly List<(double T, Point At)> Moves = [];
        public readonly List<(double T, Point At, int Hold)> Clicks = [];
        public Point Cursor { get; private set; } = start;

        public void MoveTo(Point screen)
        {
            lock (this) Moves.Add((clock.Elapsed.TotalSeconds, Cursor = screen));
        }

        public void Click(int holdMs)
        {
            lock (this) Clicks.Add((clock.Elapsed.TotalSeconds, Cursor, holdMs));
            Thread.Sleep(holdMs);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

    // The hold key is read from the keyboard by its scan code. Only F24 is pressed, which no keyboard has.
    private static void HoldKey()
    {
        const byte f24 = 0x87;
        var scan = (byte)MapVirtualKey(f24, 0);
        var isDown = typeof(InputHooks).Assembly.GetType("RogueToolbox.KeyState")!.GetMethod("IsDown")!;
        bool Down() => (bool)isDown.Invoke(null, [new MacroKey(scan, false)])!;
        var before = Down();
        keybd_event(f24, scan, 0, IntPtr.Zero);
        var held = Down();
        keybd_event(f24, scan, 2, IntPtr.Zero);
        Check(!before && held && !Down(), $"bard: the hold key is seen down only while held ({before}, {held}, {Down()})");
    }

    // Many notes through the humaniser: it varies, but never so much that a note is missed.
    private static void Humanising()
    {
        var human = new BardHumaniser(new Random(7));
        var offsets = Enumerable.Range(0, 2000).Select(_ => human.TimingOffsetMs()).ToList();
        var mean = offsets.Average();
        var spread = Math.Sqrt(offsets.Average(o => (o - mean) * (o - mean)));
        Check(offsets.All(o => Math.Abs(o) <= BardHumaniser.MostOffsetMs) && Math.Abs(mean) < 3 && spread is > 4 and < 11,
            $"bard: click times vary a little, never far (mean {mean:0.0} ms, spread {spread:0.0} ms, widest {offsets.Max(Math.Abs):0.0} ms)");
        var steps = offsets.Zip(offsets.Skip(1), (a, b) => Math.Abs(b - a)).Average();
        Check(steps > 3, $"bard: click times are not all the same ({steps:0.0} ms between notes)");

        var note = new BardNote(500, 400, 42, 51, null);
        var spots = Enumerable.Range(0, 2000).Select(_ => human.Spot(note)).ToList();
        var distances = spots.Select(p => Math.Sqrt((p.X - 500) * (p.X - 500) + (p.Y - 400) * (p.Y - 400))).ToList();
        Check(distances.All(d => d <= 42 * 0.5 + 0.01) && distances.Average() is > 5 and < 11 && distances.Count(d => d > 42 * 0.3) > 100,
            $"bard: clicks land all over the disk, more often towards the middle, never near the rim (average {distances.Average():0.0} px off, widest {distances.Max():0.0})");

        var holds = Enumerable.Range(0, 500).Select(_ => human.HoldMs()).ToList();
        Check(holds.Min() >= 28 && holds.Max() <= 95 && holds.Distinct().Count() > 15, $"bard: the button is held {holds.Min()}–{holds.Max()} ms");

        var near = human.GlideMs(0, 0, 60, 0, 84);
        var far = human.GlideMs(0, 0, 900, 0, 84);
        Check(far > near && far <= BardHumaniser.LongestGlideMs && near >= BardHumaniser.ShortestGlideMs, $"bard: a farther note takes longer to reach ({near:0} ms, {far:0} ms)");

        // Many glides of each kind from (100,100) to (700,300) in 300 ms.
        const double length = 632.46;
        double Progress((double Ms, double X, double Y) p) => ((p.X - 100) * 600 + (p.Y - 100) * 200) / (length * length);
        double Aside((double Ms, double X, double Y) p) => ((p.X - 100) * 200 - (p.Y - 100) * 600) / length;
        List<List<(double Ms, double X, double Y)>> Many(BardGlide style) => [.. Enumerable.Range(0, 200).Select(_ => human.Path(100, 100, 700, 300, 300, style))];
        var easeOut = Many(BardGlide.EaseOut);
        var overshoot = Many(BardGlide.Overshoot);
        var all = easeOut.Concat(overshoot).ToList();
        var endsRight = all.All(p => p[^1] == (300, 700, 300) && p.Zip(p.Skip(1), (x, y) => y.Ms > x.Ms).All(b => b));
        var gaps = all.SelectMany(p => p.Zip(p.Skip(1), (x, y) => y.Ms - x.Ms)).ToList();
        Check(endsRight && gaps.Min() >= 3.9 && gaps.Max() <= 14.1 && gaps.Distinct().Count() > 50,
            $"bard: every glide ends on the note on time, its steps 4–14 ms apart and uneven ({gaps.Min():0.0}–{gaps.Max():0.0} ms)");

        // Speed over each step, and where the top speed comes, as a share of the time.
        List<(double At, double Speed)> Speeds(List<(double Ms, double X, double Y)> p) =>
            [.. p.Zip(p.Skip(1), (x, y) => (At: (x.Ms + y.Ms) / 2 / 300, Speed: (Progress(y) - Progress(x)) / (y.Ms - x.Ms)))];
        double PeakAt(List<(double Ms, double X, double Y)> p) => Speeds(p).MaxBy(v => v.Speed).At;
        // How much of the way is left for the last fifth of the time: a gentle slow-down leaves little.
        double LastFifth(List<(double Ms, double X, double Y)> p) => 1 - Progress(p.Last(q => q.Ms <= 240));
        var easePast = easeOut.Max(p => p.Max(Progress));
        Check(easePast < 1.004 && easeOut.Average(PeakAt) < 0.4 && easeOut.Average(LastFifth) < 0.02,
            $"bard: an ease-out glide never goes past, is fastest early and slows down gently (furthest {easePast:0.000}, top speed at {easeOut.Average(PeakAt):P0}, last fifth {easeOut.Average(LastFifth):P1} of the way)");
        var farPast = overshoot.Average(p => p.Max(Progress));
        // The way back: from the furthest point to the target, unhurried, slowing down at the end.
        var backs = overshoot.Select(p => 300 - p.MaxBy(Progress).Ms).ToList();
        var backSteps = overshoot.Min(p => p.Count(q => q.Ms > p.MaxBy(Progress).Ms));
        Check(overshoot.All(p => p.Max(Progress) > 1.005) && farPast < 1.08 && backs.Min() >= 95 && backs.Max() <= 205 && backSteps >= 9,
            $"bard: an overshoot goes past and comes back without snapping ({(farPast - 1) * length:0} px past on average, back in {backs.Min():0}–{backs.Max():0} ms, at least {backSteps} steps)");
        var hurried = human.Path(100, 100, 700, 300, 200, BardGlide.Overshoot);
        Check(hurried.Max(Progress) < 1.004, "bard: with too little time for the way back, it doesn't overshoot");
        // Overshoots start slow; an ease-out glide leaves quicker, but not at full speed.
        double Start(List<(double Ms, double X, double Y)> p) => Speeds(p)[0].Speed / Speeds(p).Max(v => v.Speed);
        var slowStart = overshoot.Count(p => Start(p) < 0.4) / 200.0;
        Check(slowStart > 0.9 && easeOut.Average(Start) < 0.75, $"bard: glides start slow ({slowStart:P0}; ease-out at {easeOut.Average(Start):P0} of its top speed)");

        var kinds = Enumerable.Range(0, 1000).Select(_ => human.PickGlide(400)).GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());
        var hops = Enumerable.Range(0, 1000).Count(_ => human.PickGlide(20) == BardGlide.Overshoot);
        Check(kinds.Count == 2 && kinds[BardGlide.EaseOut] is > 600 and < 800 && hops == 0,
            $"bard: both kinds of glide are used, mostly ease-out ({string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))}), no overshoot on a short hop");

        var bends = easeOut.Select(p => p.Select(Aside).MaxBy(Math.Abs)).ToList();
        var sameSide = Math.Max(bends.Count(b => b > 0), bends.Count(b => b < 0)) / (double)bends.Count;
        var bendSize = bends.Average(Math.Abs);
        Check(sameSide is > 0.65 and < 0.95 && bendSize is > 8 and < 80,
            $"bard: glides bend about {bendSize:0} px, mostly the same way ({sameSide:P0})");

        // Short and level: nearly straight. Long and steep: clearly curved.
        double MostAside(List<(double Ms, double X, double Y)> p, double ax, double ay, double bx, double by)
        {
            var len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            return p.Max(q => Math.Abs((q.X - ax) * (by - ay) - (q.Y - ay) * (bx - ax)) / len);
        }
        var level = Enumerable.Range(0, 200).Average(_ => MostAside(human.Path(100, 100, 160, 104, 120), 100, 100, 160, 104));
        var steep = Enumerable.Range(0, 200).Average(_ => MostAside(human.Path(400, 100, 500, 600, 300), 400, 100, 500, 600));
        var flatLong = Enumerable.Range(0, 200).Average(_ => MostAside(human.Path(100, 400, 610, 400, 300), 100, 400, 610, 400));
        Check(level < 3 && steep > 25 && steep > flatLong * 1.5,
            $"bard: short level glides are nearly straight, long steep ones curve most ({level:0.0} px, {steep:0} px, level and long {flatLong:0} px)");

        var reactions = Enumerable.Range(0, 500).Select(_ => human.ReactionMs()).ToList();
        Check(reactions.Min() >= 150 && reactions.Max() <= 420 && reactions.Average() is > 200 and < 280,
            $"bard: the hand reacts to a note {reactions.Min():0}–{reactions.Max():0} ms after it shows, {reactions.Average():0} on average");

        var creeps = Enumerable.Range(0, 1000).Select(_ => human.Creep()).Select(c => Math.Sqrt(c.X * c.X + c.Y * c.Y)).ToList();
        var stillRests = creeps.Count(c => c == 0);
        Check(stillRests is > 450 and < 750 && creeps.Max() <= 3.01 && creeps.Where(c => c > 0).Min() >= 1,
            $"bard: a resting hand mostly stays still ({stillRests} of 1000), otherwise creeps 1–3 px");
        var justInTime = Enumerable.Range(0, 1000).Count(_ => human.ArriveJustInTime());
        Check(justInTime is > 300 and < 600, $"bard: about half the glides end just before the beat ({justInTime} of 1000)");

        var still = human.Path(100, 100, 100.5, 100, 160);
        Check(still.Count == 1 && still[0] == (160, 100.5, 100), "bard: no glide for a note under the mouse");
    }

    // A ring that shrinks at the game's pace, read every 33 ms, from 1.6 times the rim to the rim.
    private static void Timing()
    {
        const double outer = 50;
        const double speed = outer * BardTimer.UsualShrink;
        double RingAt(double t, double start) => outer * 1.6 - speed * (t - start);
        List<(double T, double X)> Play(BardTimer timer, params (double X, double Start)[] notes)
        {
            var clicks = new List<(double, double)>();
            for (var t = 0.0; t < 3; t += 0.033)
            {
                var seen = notes.Where(n => t >= n.Start && RingAt(t, n.Start) > outer * 0.85)
                    .Select(n => new BardNote(n.X, 300, 42, outer, RingAt(t, n.Start) > outer * 1.08 ? RingAt(t, n.Start) : null));
                timer.Saw(TimeSpan.FromSeconds(t), seen);
                clicks.AddRange(timer.Take(TimeSpan.FromSeconds(t)).Select(c => (t, c.X)));
            }
            return clicks;
        }
        var due = outer * 0.6 / speed;   // 1 s after it shows

        var one = Play(new BardTimer(), (200, 0.2));
        Check(one.Count == 1 && Math.Abs(one[0].T - (0.2 + due)) < 0.04, $"bard: one note, one click as the ring meets the rim ({string.Join(", ", one)})");

        var early = Play(new BardTimer { Offset = TimeSpan.FromMilliseconds(-100) }, (200, 0.2));
        Check(early.Count == 1 && Math.Abs(early[0].T - (0.1 + due)) < 0.04, $"bard: 100 ms earlier when asked ({string.Join(", ", early)})");

        var two = Play(new BardTimer(), (600, 0.3), (200, 0.1));
        Check(two.Count == 2 && two[0].X == 200 && two[1].X == 600, $"bard: two notes, each once, in their order ({string.Join(", ", two)})");

        var timer = new BardTimer();
        for (var t = 0.0; t < 2; t += 0.033)
        {
            timer.Saw(TimeSpan.FromSeconds(t), [new BardNote(200, 200, 42, 50, null)]);
            Check(timer.Take(TimeSpan.FromSeconds(t)).Count == 0, "bard: a note with no ring is never clicked");
        }
    }

    // Notes drawn into a picture as the game draws them: light disk with a number, dark rim, thin white ring.
    private static void Finding()
    {
        foreach (var scale in new[] { 1.0, 0.5 })
        {
            using var picture = Ground((int)(1920 * scale), (int)(1080 * scale));
            DrawNote(picture, 500 * scale, 400 * scale, 42 * scale, 51 * scale, 70 * scale);
            var notes = BardNoteFinder.Find(picture);
            var ok = notes.Count == 1 && Math.Abs(notes[0].X - 500 * scale) < 2 && Math.Abs(notes[0].Y - 400 * scale) < 2
                     && Math.Abs(notes[0].Outer - 51 * scale) < 2.5 && notes[0].Approach is { } ring && Math.Abs(ring - 70 * scale) < 3;
            Check(ok, $"bard: a note found at {scale:0.0} size ({string.Join(", ", notes)})");
        }

        // Two notes overlapping as in the recording: the later one partly over the earlier.
        using var both = Ground(1920, 1080);
        DrawNote(both, 560, 490, 42, 51, 66);
        DrawNote(both, 602, 503, 42, 51, 72);
        var found = BardNoteFinder.Find(both);
        Check(found.Count == 2 && found.Any(n => Math.Abs(n.X - 602) < 3 && Math.Abs(n.Y - 503) < 3), $"bard: overlapping notes both found ({string.Join(", ", found)})");

        using var empty = Ground(1920, 1080);
        Check(BardNoteFinder.Find(empty).Count == 0, "bard: no notes on plain ground");
    }

    private static Picture Ground(int width, int height)
    {
        var picture = new Picture(width, height);
        for (var i = 0; i < width * height; i++) (picture.Bytes[i * 4], picture.Bytes[i * 4 + 1], picture.Bytes[i * 4 + 2]) = ((byte)94, (byte)167, (byte)157);
        return picture;
    }

    private static void DrawNote(Picture picture, double cx, double cy, double inner, double outer, double ring)
    {
        for (var y = 0; y < picture.Height; y++)
            for (var x = 0; x < picture.Width; x++)
            {
                var d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                (byte R, byte G, byte B)? colour =
                    d < inner ? (Math.Abs(x - cx) < inner * 0.07 && Math.Abs(y - cy) < inner * 0.35 ? ((byte)40, (byte)40, (byte)40) : ((byte)225, (byte)228, (byte)207))
                    : d < outer ? ((byte)35, (byte)38, (byte)21)
                    : Math.Abs(d - ring - 1) <= 1.5 ? ((byte)250, (byte)250, (byte)242)
                    : null;
                if (colour is not { } c) continue;
                var at = y * picture.Stride + x * 4;
                (picture.Bytes[at], picture.Bytes[at + 1], picture.Bytes[at + 2]) = (c.B, c.G, c.R);
            }
    }

    // The player against a window the size of a small game window with a note whose ring really shrinks: one click, on the note, at the rim.
    private static async Task Playing(bool humanise, bool holding)
    {
        const double inner = 42, outer = 51, start = 1.6 * outer;
        var canvas = new Canvas { Background = new SolidColorBrush(Color.FromRgb(157, 167, 94)) };
        var disk = new Ellipse
        {
            Width = outer * 2, Height = outer * 2, Fill = new SolidColorBrush(Color.FromRgb(225, 228, 207)),
            Stroke = new SolidColorBrush(Color.FromRgb(35, 38, 21)), StrokeThickness = outer - inner,
        };
        Canvas.SetLeft(disk, 150 - outer);
        Canvas.SetTop(disk, 150 - outer);
        var ring = new Ellipse { Stroke = new SolidColorBrush(Color.FromRgb(250, 250, 242)), StrokeThickness = 3 };
        canvas.Children.Add(disk);
        canvas.Children.Add(ring);
        var window = new Window
        {
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true,
            ShowActivated = false, Left = 60, Top = 60, Width = 800, Height = 500, Content = canvas,
        };
        var clock = Stopwatch.StartNew();
        var shown = 0.3;   // seconds: the ring appears after the player has had a few empty looks
        // Its inner edge, which is what the finder measures, from 1.6 times the rim down past it.
        double RingAt(double t) => start - outer * BardTimer.UsualShrink * (t - shown);
        void Draw(object? sender, EventArgs e)
        {
            var t = clock.Elapsed.TotalSeconds;
            ring.Visibility = t >= shown && RingAt(t) > inner ? Visibility.Visible : Visibility.Hidden;
            disk.Visibility = t >= shown ? Visibility.Visible : Visibility.Hidden;   // as in the game, both appear together
            var size = 2 * (RingAt(t) + 3);
            ring.Width = ring.Height = Math.Max(0, size);
            Canvas.SetLeft(ring, 150 - size / 2);
            Canvas.SetTop(ring, 150 - size / 2);
        }
        CompositionTarget.Rendering += Draw;
        window.Show();
        var corner = window.PointToScreen(new Point(0, 0));
        var dpi = PresentationSource.FromVisual(window)!.CompositionTarget!.TransformToDevice.M11;
        var area = new Int32Rect((int)corner.X, (int)corner.Y, (int)(800 * dpi), (int)(500 * dpi));
        var settings = new BardSettings { Enabled = true, Humanise = humanise };
        var mouse = new FakeMouse(new Point(area.X + 700 * dpi, area.Y + 420 * dpi), clock);
        using (new BardPlayer(() => area, a => ScreenCapture.Capture(a), mouse, settings, () => true, () => holding, new Random(3)))
            await Task.Delay(TimeSpan.FromSeconds(shown + 1.6));
        CompositionTarget.Rendering -= Draw;
        window.Close();

        var due = shown + (start - outer) / (outer * BardTimer.UsualShrink);
        var middle = new Point(area.X + 150 * dpi, area.Y + 150 * dpi);
        var clicks = mouse.Clicks;
        var said = $"due {due:0.000} s; clicks {string.Join(", ", clicks.Select(c => $"{c.T:0.000} s at {c.At.X:0},{c.At.Y:0} held {c.Hold}"))}; middle {middle.X:0},{middle.Y:0}; {mouse.Moves.Count} moves";
        if (!holding)
        {
            Check(clicks.Count == 0 && mouse.Moves.Count == 0, $"bard: nothing is clicked while the hold key is up ({said})");
            return;
        }
        if (!humanise)
        {
            // A screen copy of a WPF window is a frame or two behind at times, so within 65 ms.
            Check(clicks.Count == 1 && Math.Abs(clicks[0].T - due) < 0.065 && (clicks[0].At - middle).Length < 6 * dpi,
                $"bard: the player clicks the moving note once, as its ring meets the rim ({said})");
            return;
        }
        // Humanised: sets off soon after the note shows, glides over in many small moves, rests on it (a little
        // drift) and clicks on the beat.
        var moves = mouse.Moves.Where(m => clicks.Count > 0 && m.T <= clicks[0].T).ToList();
        var setOff = moves.Count > 0 ? moves[0].T : 0;
        var arrived = moves.FirstOrDefault(m => (m.At - middle).Length < inner * 0.8 * dpi).T;
        var ok = clicks.Count == 1 && Math.Abs(clicks[0].T - due) < (BardHumaniser.MostOffsetMs + 50) / 1000
                 && (clicks[0].At - middle).Length < inner * 0.8 * dpi && moves.Count >= 15
                 && setOff - shown is > 0.15 and < 1.0 && clicks[0].T - arrived >= 0 && clicks[0].Hold >= 15;
        Check(ok, $"bard: humanised, the hand sets off soon after the note shows, rests on it and clicks on the beat ({said}; set off {(setOff - shown) * 1000:0} ms after it showed, on the note {(clicks[0].T - arrived) * 1000:0} ms before the click)");
    }
}
