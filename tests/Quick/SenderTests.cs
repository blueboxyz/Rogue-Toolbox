using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using RogueToolbox;
using static Support;

/// <summary>
/// The app pressing a key just as you press one must not leave the hooks and the UI thread waiting for each
/// other. Only F24 is pressed, which no keyboard has.
/// </summary>
static class SenderTests
{
    [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);

    private const byte F24 = 0x87;

    public static void Run()
    {
        Dispatcher? ui = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            ui = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();

        var scan = (byte)MapVirtualKey(F24, 0);
        var type = typeof(InputHooks).Assembly.GetType("RogueToolbox.InputSender")!;
        var sender = ui!.Invoke(() => Activator.CreateInstance(type, nonPublic: true))!;
        var key = type.GetMethod("Key")!;
        var sent = type.GetMethod("Sent")!;
        var hooks = ui.Invoke(() => new InputHooks());
        try
        {
            var (asked, pressed) = (0, 0);
            ui.Invoke(() =>
            {
                hooks.ShouldBlock = k =>
                {
                    if (k.ScanCode == scan) asked++;
                    return false;
                };
                hooks.KeyPressed += (code, _, _) => { if (code == F24) pressed++; };
            });

            long sending = 0;
            var work = ui.BeginInvoke(() =>
            {
                Thread.Sleep(60);   // meanwhile your key arrives, and the hook asks this thread about it
                var watch = Stopwatch.StartNew();
                key.Invoke(sender, [(int)scan, false, false]);
                sending = watch.ElapsedMilliseconds;
            });
            Thread.Sleep(20);
            keybd_event(F24, scan, 0, 0);   // "yours": not stamped as the app's
            work.Wait();
            keybd_event(F24, scan, 2, 0);
            Check("sending from the window doesn't wait for the hooks", sending < 50, $"{sending} ms");
            Check("so your key is still asked about, not given up on",
                SpinWait.SpinUntil(() => ui.Invoke(() => asked == 1), 1000), $"asked {asked}");

            // What the window sends still arrives, in order: a press and release of the app's own.
            Thread.Sleep(100);
            ui.Invoke(() => pressed = 0);
            var done = ui.Invoke(() =>
            {
                key.Invoke(sender, [(int)scan, false, true]);
                key.Invoke(sender, [(int)scan, false, false]);
                return (Task)sent.Invoke(sender, null)!;
            });
            Check("what was sent is reported as sent", done.Wait(1000));
            Check("and arrives", SpinWait.SpinUntil(() => ui.Invoke(() => pressed == 1), 1000), $"pressed {pressed}");
        }
        finally
        {
            hooks.Dispose();
            ui.InvokeShutdown();
            thread.Join(2000);
        }
    }
}
