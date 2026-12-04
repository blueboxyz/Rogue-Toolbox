using System.Diagnostics;
using System.Windows.Threading;
using RogueToolbox;
using static Support;

/// <summary>
/// What happens on an error nothing caught, and the input hooks' own thread. Only F24 is pressed, which no
/// keyboard has.
/// </summary>
static class CrashTests
{
    public static void Run()
    {
        Held();
        Guard();
        Questions();
        Hooks();
    }

    private static void Held()
    {
        var held = new HeldInput();
        held.Key(0x21, false, true);
        held.Key(0x48, true, true);
        held.Button(false, true);
        held.Button(true, true);
        held.Button(true, false);
        held.Key(0x22, false, true);
        held.Key(0x22, false, false);
        var all = held.TakeAll();
        Check("what is still held is let go of",
            all.Count == 3 && all.Contains(new HeldItem(0x21, false, false, false)) && all.Contains(new HeldItem(0x48, true, false, false))
            && all.Contains(new HeldItem(0, false, true, false)), string.Join(", ", all));
        Check("and then forgotten", held.TakeAll().Count == 0);

        Parallel.For(0, 1000, i => held.Key(i % 50, false, i % 2 == 0));
        Parallel.For(0, 50, i => held.Key(i, false, false));
        Check("safe from several threads", held.TakeAll().Count == 0);
    }

    private static void Guard()
    {
        var now = TimeSpan.Zero;
        var (released, logged) = (0, new List<string>());
        var guard = new CrashGuard(logged.Add, () => released++, () => now);
        var error = new InvalidOperationException("boom");

        var goOn = Enumerable.Range(0, CrashGuard.MostTogether - 1).All(_ => guard.Handle(error, "error", fatal: false));
        Check("a few errors: the app carries on", goOn);
        Check("each lets go of the keys and is written down",
            released == CrashGuard.MostTogether - 1 && logged.Count == released && logged[0].Contains("boom"));
        Check("too many close together: it closes", !guard.Handle(error, "error", fatal: false));
        now += CrashGuard.Window + TimeSpan.FromSeconds(1);
        Check("after a quiet while it carries on again", guard.Handle(error, "error", fatal: false));
        Check("a fatal one never carries on", !guard.Handle(error, "fatal error", fatal: true) && released == CrashGuard.MostTogether + 2);

        logged.Clear();
        var failing = new CrashGuard(logged.Add, () => throw new InvalidOperationException("no keys"), () => now);
        failing.Handle(error, "error", fatal: false);
        Check("a failure letting go is written down too", logged.Count == 2 && logged.Any(l => l.Contains("no keys")) && logged.Any(l => l.Contains("boom")));
        var silent = new CrashGuard(_ => throw new System.IO.IOException("disk"), () => released++, () => now);
        Check("a failure writing it down still lets go", silent.Handle(error, "error", fatal: false) && released == CrashGuard.MostTogether + 3);
    }

    private static void Questions()
    {
        var (ui, stop) = UiThread();
        try
        {
            var watch = Stopwatch.StartNew();
            Check("an idle window answers", UiQuestion.Ask(ui, () => true, TimeSpan.FromSeconds(2)));
            Check("quickly", watch.ElapsedMilliseconds < 500, $"{watch.ElapsedMilliseconds} ms");

            var asked = false;
            ui.BeginInvoke(() => Thread.Sleep(600));
            Thread.Sleep(50);
            watch.Restart();
            var answer = UiQuestion.Ask(ui, () => asked = true, TimeSpan.FromMilliseconds(100));
            var waited = watch.ElapsedMilliseconds;
            Check("a busy window counts as no", !answer);
            Check("without waiting for it", waited < 300, $"{waited} ms");
            ui.Invoke(() => { });   // the busy work is over
            Check("and the question never runs late", !asked);

            var order = new List<int>();
            ui.BeginInvoke(DispatcherPriority.Send, () => order.Add(1));
            UiQuestion.Ask(ui, () =>
            {
                order.Add(2);
                return true;
            }, TimeSpan.FromSeconds(2));
            ui.BeginInvoke(DispatcherPriority.Send, () => order.Add(3));
            ui.Invoke(() => { });
            Check("posts and questions stay in order", order.SequenceEqual([1, 2, 3]), string.Join(",", order));
        }
        finally
        {
            stop();
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

    // F24: on no keyboard, and used by nothing, so pressing it for real disturbs nothing.
    private const byte F24 = 0x87;

    private static void TapF24()
    {
        var scan = (byte)MapVirtualKey(F24, 0);
        keybd_event(F24, scan, 0, 0);
        keybd_event(F24, scan, 2, 0);
    }

    // The real hooks, for a moment, with an F24 sent through them.
    private static void Hooks()
    {
        var (ui, stop) = UiThread();
        try
        {
            var hooks = ui.Invoke(() => new InputHooks());
            var thread = typeof(InputHooks).GetField("_thread", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .GetValue(hooks) as Thread;
            Check("the hooks run on a thread of their own", thread is { IsAlive: true } && thread != ui.Thread);

            var f24 = (int)MapVirtualKey(F24, 0);
            var (pressed, own, asked, block) = (0, 0, 0, false);
            ui.Invoke(() =>
            {
                hooks.KeyPressed += (key, _, _) => { if (key == F24) pressed++; };
                hooks.OwnKeyPressed += key => { if (key.ScanCode == f24) own++; };
                hooks.ShouldBlock = key =>
                {
                    if (key.ScanCode != f24) return false;
                    asked++;
                    return block;
                };
            });
            bool Within(int milliseconds, Func<bool> done)
            {
                var watch = Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < milliseconds)
                {
                    if (ui.Invoke(done)) return true;
                    Thread.Sleep(10);
                }
                return false;
            }

            TapF24();
            Check("a key goes through the hooks to the window", Within(1000, () => pressed == 1 && own == 1 && asked == 1),
                $"pressed {pressed}, own {own}, asked {asked}");

            ui.Invoke(() => (block, pressed, own, asked) = (true, 0, 0, 0));
            TapF24();
            Check("a key the window wants is kept", Within(1000, () => own == 1 && asked == 1) && ui.Invoke(() => pressed == 0),
                $"pressed {pressed}, own {own}, asked {asked}");

            // A busy window: the key goes on without its answer, and is still reported once it is free again.
            ui.Invoke(() => (pressed, own, asked) = (0, 0, 0));
            ui.BeginInvoke(() => Thread.Sleep(700));
            Thread.Sleep(50);
            var busy = Stopwatch.StartNew();
            TapF24();
            Check("a busy window: the key is not kept", Within(2000, () => pressed == 1 && own == 1 && asked == 0),
                $"pressed {pressed}, own {own}, asked {asked}");
            Check("reported once the window is free", busy.ElapsedMilliseconds >= 600, $"{busy.ElapsedMilliseconds} ms");

            // Anti backfire's question is answered on the hook thread itself: a busy window can't make it late.
            var keptOnHook = 0;
            hooks.KeepKey = (scan, _, _) =>
            {
                if (scan != f24) return false;
                Interlocked.Increment(ref keptOnHook);
                return true;
            };
            ui.Invoke(() => (block, pressed, own, asked) = (false, 0, 0, 0));
            ui.BeginInvoke(() => Thread.Sleep(500));
            Thread.Sleep(50);
            TapF24();
            var answered = SpinWait.SpinUntil(() => Volatile.Read(ref keptOnHook) == 2, 300);
            Check("a key kept on the hook thread is answered while the window is busy", answered, $"{keptOnHook} answers");
            ui.Invoke(() => { });
            Thread.Sleep(100);
            Check("and nothing of it reaches the window", ui.Invoke(() => pressed == 0 && own == 0 && asked == 0),
                $"pressed {pressed}, own {own}, asked {asked}");
            hooks.KeepKey = null;

            // Even with the window busy, they close at once.
            ui.BeginInvoke(() => Thread.Sleep(500));
            var watch = Stopwatch.StartNew();
            hooks.Dispose();
            Check("and stop when asked", thread is { IsAlive: false } && watch.ElapsedMilliseconds < 400, $"{watch.ElapsedMilliseconds} ms");
        }
        finally
        {
            stop();
        }
    }

    private static (Dispatcher Ui, Action Stop) UiThread()
    {
        Dispatcher? ui = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            ui = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        ready.Wait();
        return (ui!, () =>
        {
            ui!.InvokeShutdown();
            thread.Join(2000);
        });
    }
}
