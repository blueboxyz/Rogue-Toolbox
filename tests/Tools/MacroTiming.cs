using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>
/// Where the time of an inventory macro goes: Tests.exe macrotime &lt;project folder&gt;. Nothing is pressed: the
/// macro runs against a pretend game that reacts one frame (at 60 a second) after each input, and sees the
/// inventory as the watcher does. The reading costs use tests/data/5.webp.
/// </summary>
static class MacroTiming
{
    public static async Task Run()
    {
        foreach (var ms in new[] { 10, 25, 40 })
        {
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 20; i++) await Task.Delay(ms);
            Console.WriteLine($"  Task.Delay({ms}) really takes {watch.Elapsed.TotalMilliseconds / 20:0.0} ms");
        }

        await Reading();

        Macro Item(params MacroAction[] extra)
        {
            var macro = new Macro { Name = "t", Steps = [new() { Action = MacroAction.OpenInventory }, new() { Action = MacroAction.LeftClickItem, Value = "Repair" }] };
            macro.Steps.AddRange(extra.Select(a => new MacroStep { Action = a }));
            return macro;
        }
        var repair = Item(MacroAction.LeftClick, MacroAction.CloseInventory);
        foreach (var (name, shiftLock) in new[] { ("open, click item, click, close", false), ("same with Shiftlock", true) })
        {
            double total = 0, click = 0, shut = 0;
            const int Runs = 15;
            for (var i = 0; i < Runs; i++)
            {
                var game = new TimedGame { ShiftLock = shiftLock };
                var runner = new MacroRunner(game, game);
                game.Clock.Restart();
                var outcome = await runner.RunAsync(repair);
                total += game.Clock.Elapsed.TotalMilliseconds;
                click += game.CardClickAt;
                shut += game.ClosePressedAt;
                if (outcome != "t: done.") Check(false, outcome ?? "did not run");
                await Task.Delay(50);
            }
            Console.WriteLine($"  {name}: item clicked after {click / Runs:0} ms, close pressed after {shut / Runs:0} ms, macro over after {total / Runs:0} ms");
        }
    }

    private static async Task Reading()
    {
        var shot = new BitmapImage(new Uri(Picture("5.webp")));
        var watcher = typeof(CooldownTracker).Assembly.GetType("RogueToolbox.InventoryWatcher")!;
        var panel = (Int32Rect)watcher.GetMethod("Panel")!.Invoke(null, [shot.PixelWidth, shot.PixelHeight, 1.0])!;
        var buffer = new byte[panel.Width * panel.Height * 4];
        new FormatConvertedBitmap(new CroppedBitmap(shot, panel), PixelFormats.Bgra32, null, 0).CopyPixels(buffer, panel.Width * 4, 0);
        var region = BitmapSource.Create(panel.Width, panel.Height, 96, 96, PixelFormats.Bgr32, null, buffer, panel.Width * 4);
        region.Freeze();

        for (var i = 0; i < 20; i++) InventoryFinder.Find(region);
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 50; i++) InventoryFinder.Find(region);
        var cards = InventoryFinder.Find(region);
        Console.WriteLine($"  find the {cards.Count} cards: {watch.Elapsed.TotalMilliseconds / 51:0.0} ms");

        var candidates = MoveMatcher.Candidates(new Profile(), Database());
        var cache = new SlotTextCache();
        watch.Restart();
        foreach (var card in cards) await cache.ReadAsync(region, card.Rect, t => MoveMatcher.Match(t, candidates) is not null);
        Console.WriteLine($"  read all cards the first time (OCR): {watch.Elapsed.TotalMilliseconds:0} ms");
        watch.Restart();
        for (var i = 0; i < 20; i++)
            foreach (var card in cards) cache.TryGet(region, card.Rect, out _);
        Console.WriteLine($"  recognise all cards again: {watch.Elapsed.TotalMilliseconds / 20:0.0} ms");
    }

    private sealed class TimedGame : IMacroGame, IMacroInput
    {
        private const double Frame = 1000.0 / 60;
        public readonly Stopwatch Clock = Stopwatch.StartNew();
        public double CardClickAt, ClosePressedAt;
        public bool ShiftLock;
        private bool _open;
        private double _changedAt = -1000;
        private Point _cursor = new(900, 100);

        // The game draws the change a frame later; while a macro runs the watcher then needs one look to see it
        // open and two to see it closed, a look a frame.
        private bool Seen => Clock.Elapsed.TotalMilliseconds >= _changedAt + Frame * (_open ? 1 : 2) + 3 ? _open : !_open;
        public bool CardAt(Point p) => Seen;
        public int InventoryLooks => (int)(Clock.Elapsed.TotalMilliseconds / Frame);
        public bool CanRun => true;
        public bool InventoryOpen => Seen;
        public Int32Rect Area => new(0, 0, 1000, 600);
        public Int32Rect? FindItem(string name) => Seen ? new Int32Rect(100, 200, 50, 50) : null;
        public Task<Int32Rect?> FindMenuButtonAsync() => Task.FromResult<Int32Rect?>(null);
        public Point Cursor => ShiftLock && Clock.Elapsed.TotalMilliseconds - _movedAt >= Frame ? new Point(500, 300) : _cursor;
        private double _movedAt;
        public void MoveTo(Point p) => (_cursor, _movedAt) = (p, Clock.Elapsed.TotalMilliseconds);

        public Task PressKeyAsync(MacroKey key, int holdMs)
        {
            if (key.ScanCode == MacroKeys.Backquote)
            {
                (_open, _changedAt) = (!_open, Clock.Elapsed.TotalMilliseconds);
                if (!_open) ClosePressedAt = _changedAt;
            }
            if (key.ScanCode == MacroKeys.LeftShift) ShiftLock = !ShiftLock;
            return Task.Delay(holdMs);   // as InputSender holds it
        }

        public void HoldMouse(bool hold) { }

        public void MoveBy(int right) { }

        public Task ClickAsync(bool right, int holdMs)
        {
            if (CardClickAt == 0) CardClickAt = Clock.Elapsed.TotalMilliseconds;
            return Task.Delay(holdMs);
        }
    }
}
