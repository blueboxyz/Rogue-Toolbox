using System.IO;
using System.Windows.Threading;
using RogueToolbox;
using static Support;

/// <summary>The temporary log of late and dropped input.</summary>
static class InputDelayTests
{
    public static void Run()
    {
        var file = Path.Combine(Path.GetTempPath(), $"input-delays-test-{Environment.ProcessId}.log");
        File.Delete(file);
        Dispatcher? ui = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            ui = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.Start();
        ready.Wait();
        try
        {
            InputDelayLog.Start(ui!, file);
            Thread.Sleep(100);
            ui!.Invoke(() => { });
            ui.BeginInvoke(() =>
            {
                using (InputDelayLog.Doing("testing a stall")) Thread.Sleep(300);
            });
            Thread.Sleep(500);
            InputDelayLog.Moved(5);
            InputDelayLog.Moved(120);
            InputDelayLog.Moved(80);
            InputDelayLog.Moved(0);
            for (var i = 0; i < 3; i++) InputDelayLog.Dropped();
            Thread.Sleep(400);
            InputDelayLog.Stop();

            var text = File.ReadAllText(file);
            Check("a busy app is written down with what it was doing",
                text.Contains("APP BUSY") && text.Contains("while testing a stall"), text);
            Check("late movements are summed up", text.Contains("MOUSE LATE: 2 movements held up, the worst by 120 ms"), text);
            Check("dropped movements are summed up", text.Contains("MOUSE DROPPED: a macro threw away 3 movements"), text);
            InputDelayLog.Note("after stopping");
            Check("nothing is written after stopping", !File.ReadAllText(file).Contains("after stopping"));
        }
        finally
        {
            InputDelayLog.Stop();
            ui!.InvokeShutdown();
            thread.Join(2000);
            File.Delete(file);
        }
    }
}
