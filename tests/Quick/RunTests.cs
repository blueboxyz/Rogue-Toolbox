using RogueToolbox;
using static Support;

/// <summary>The running rules against made-up key presses: nothing is really pressed.</summary>
static class RunTests
{
    public static void Run()
    {
        // "w+" press, "w-" release; the answer is what is sent, with "x" first when your own event was kept back.
        var run = new RunAssist { Directions = true, BlockRun = true };
        double now = 0;
        bool mayStart = true, mayRun = true, busy = false;
        string Key(string what, double after = 1000)
        {
            now += after;
            var send = new List<RunStep>();
            var taken = run.Key(Enum.Parse<RunKey>(what[..^1], true), what[^1] == '+', now, mayStart, mayRun, busy, send);
            return (taken ? "x " : "") + Text(send);
        }
        static string Text(List<RunStep> send) => string.Join(" ",
            send.Where(s => s.WaitMs == 0).Select(s => s.Key.ToString().ToLowerInvariant() + (s.Down ? "+" : "-")));
        void Is(string what, string got, string wanted) => Check(what, got.Trim() == wanted, $"got \"{got}\"");

        Is("plain W is left alone", Key("w+") + Key("w-"), "");
        Is("a single A is left alone", Key("a+") + Key("a-"), "");

        Key("a+"); Key("a-", 50);
        Is("double tap A: double tap W, arrow tap, A passes", Key("a+", 100), "w+ w- w+ up+ up-");
        Is("letting go ends the run", Key("a-"), "w-");
        Key("a+"); Key("a-", 50);
        Is("two slow taps do nothing", Key("a+", 400), "");
        Key("a-");

        Key("s+"); Key("s-", 50);
        Is("double tap S: runs backwards with the down arrow", Key("s+", 100), "x down+ w+ w- w+ up+ up-");
        Is("release S: everything held for you is let go", Key("s-"), "x down- w-");

        Key("d+"); Key("d-", 50); Key("d+", 100);
        Is("steering forward holds the up arrow, W is kept back", Key("w+"), "x up+");
        Is("and releasing W lets only the arrow go", Key("w-"), "x up-");
        Is("block while running sideways keeps running", Key("f+"), "x w- w+ w- f+ w+ up+ up-");
        Is("block released", Key("f-"), "x f-");
        Is("Q ends the run first, then dashes", Key("q+"), "x w- q+");
        Key("q-"); Key("d-");

        Key("w+"); Key("w-", 50); Key("w+", 100);
        Is("block while running forward: stop, block, run again", Key("f+"), "x w- w+ w- f+ w+");
        Key("f-");
        Key("a+");
        Is("let go of W while running with A: keeps running left", Key("w-"), "x up+ up-");
        Is("then letting go of A ends it", Key("a-"), "w-");

        Key("w+");
        Is("walking, not running: F is a plain block", Key("f+"), "");
        Key("f-"); Key("w-");

        mayStart = mayRun = false;   // chat open, or not in the game
        Key("a+"); Key("a-", 50);
        Is("not in the game: double tap does nothing", Key("a+", 100), "");
        Key("a-");
        mayStart = mayRun = true;
        Key("a+"); Key("a-", 50); Key("a+", 100);
        mayRun = false;
        var stop = new List<RunStep>();
        run.Stop(stop);
        Is("losing the game lets go of W", Text(stop), "w-");
        Check("and the run is over", !run.Steering);
        Is("the A release afterwards is not kept back", Key("a-"), "");
        mayRun = true;

        busy = true;
        Is("while keys are still being sent, yours wait in line", Key("w+") + " " + Key("w-"), "x w+ x w-");
        busy = false;

        // Casting
        run.CastRun = true;
        Key("w+"); Key("w-", 50); Key("w+", 100);
        Is("click with no spell in hand is a plain click", Key("click+") + Key("click-"), "");
        run.SpellReady = true;
        Is("casting while running keeps running", Key("click+"), "x w- w+ w- click+ w+");
        Is("and the button is let go for you", Key("click-"), "x click-");
        Key("w-");
        Key("w+");
        Is("walking: a cast is a plain click", Key("click+") + Key("click-"), "");
        run.WhenWalking = true;
        Is("with the walking setting it runs on", Key("click+"), "x w- w+ w- click+ w+");
        Key("click-"); Key("w-"); Key("w+");
        Is("and F while walking too", Key("f+"), "x w- w+ w- f+ w+");
        Key("f-"); Key("w-");
        run.SpellReady = run.WhenWalking = false;

        // Movestacking: attacks keep the run
        run.CastRun = false;
        run.MoveStack = true;
        Key("w+"); Key("w-", 50); Key("w+", 100);
        Check("a forward run is known", run.Running);
        Is("a click that is not an attack is a plain click", Key("click+") + Key("click-"), "");
        run.AttackReady = true;
        Is("attacking while running keeps running", Key("click+"), "x w- w+ w- click+ w+");
        Is("and the button is let go for you", Key("click-"), "x click-");
        Key("w-");
        Check("not running after letting go of W", !run.Running);
        Key("w+");
        Is("walking: an attack is a plain click", Key("click+") + Key("click-"), "");
        Key("w-");
        run.MoveStack = false;
        Key("w+"); Key("w-", 50); Key("w+", 100);
        Is("movestacking off: a plain click", Key("click+") + Key("click-"), "");
        Key("w-");
        run.AttackReady = false;
        run.CastRun = true;

        run.DoubleTapMs = 400;
        Key("a+"); Key("a-", 50);
        Is("a longer double tap time accepts a slower tap", Key("a+", 300), "w+ w- w+ up+ up-");
        Key("a-");
        run.DoubleTapMs = RunAssist.SideTapMs;

        // Climbing: Space twice and a slow, steady drain
        bool Climb(Func<double, double> mana, int spaces)
        {
            var climb = new ClimbDetector();
            for (var i = 0; i < spaces; i++) climb.Space(0.2 * i);
            for (var t = 0.3; t < 1.6; t += 0.125) climb.Mana(t, mana(t));
            return climb.Climbing;
        }
        Check("climbing: two spaces and a slow drain", Climb(t => 80 - 6.5 * t, 2));
        Check("a double jump with steady mana is not climbing", !Climb(_ => 80, 2));
        Check("sprinting drains too fast to be climbing", !Climb(t => 80 - 22 * t, 2));
        Check("a drain without the two spaces is not climbing", !Climb(t => 80 - 6.5 * t, 0));
        {
            var climb = new ClimbDetector();
            climb.Space(0); climb.Space(0.2);
            for (var t = 0.3; t < 1.6; t += 0.125) climb.Mana(t, 80 - 6.5 * t);
            climb.Space(2);
            Check("Space ends the climb", !climb.Climbing);
        }

        // The mana level, from a made-up bar
        foreach (var full in new[] { 0.0, 50, 100 })
        {
            const int Width = 30, Height = 340;
            var surface = new System.Windows.Media.DrawingVisual();
            using (var c = surface.RenderOpen())
            {
                c.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(82, 64, 73)), null, new System.Windows.Rect(0, 0, Width, Height));
                var y = new ManaBar(new System.Windows.Int32Rect(0, 0, Width, Height)).YAt(full);
                if (full > 0) c.DrawRectangle(System.Windows.Media.Brushes.DeepSkyBlue, null, new System.Windows.Rect(0, y, Width, Height - y));
            }
            var shot = new System.Windows.Media.Imaging.RenderTargetBitmap(Width, Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            shot.Render(surface);
            var read = ManaLevelReader.Read(shot);
            Check($"mana bar {full}% reads as {read:0}%", Math.Abs(read - full) <= 3);
        }

        run.Directions = run.BlockRun = run.CastRun = false;
        Key("s+"); Key("s-", 50);
        Is("both switched off: nothing", Key("s+", 100), "");
    }
}
