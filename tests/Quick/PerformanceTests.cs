using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using RogueToolbox;
using static Support;

/// <summary>The graphs' readings and drawing, the response delay they show, and the key that brings the app forward.</summary>
static class PerformanceTests
{
    public static async Task Run()
    {
        History();
        Drawing();
        FrontKey();
        await Delay();
    }

    private static PerformanceSample At(double seconds, double cpu = 1, double delay = 0, bool inGame = false) =>
        new(TimeSpan.FromSeconds(seconds), cpu, delay, inGame);

    private static void History()
    {
        var history = new PerformanceHistory();
        for (var i = 0; i <= 400; i++) history.Add(At(i));
        Check(history.Samples.First().At == TimeSpan.FromSeconds(100) && history.Newest!.At == TimeSpan.FromSeconds(400),
            "five minutes of readings are kept");
        Check(PerformanceHistory.Top(0, 5) == 5 && PerformanceHistory.Top(7, 5) == 10 && PerformanceHistory.Top(130, 100) == 200
              && PerformanceHistory.Top(500, 100) == 500 && PerformanceHistory.Top(2100, 100) == 5000,
            "the graph's top is the next round number");
    }

    private static void Drawing()
    {
        var history = new PerformanceHistory();
        var graph = new PerformanceGraph();
        graph.Measure(new Size(600, 110));
        graph.Arrange(new Rect(0, 0, 600, 110));
        graph.Show(history, s => s.Cpu, "0.0", "%", 5);
        Picture(graph);   // empty
        for (var i = 0; i < 1200; i++) history.Add(At(i * 0.25, cpu: i == 600 ? 18 : 2, inGame: i is > 300 and < 700));
        graph.Show(history, s => s.Cpu, "0.0", "%", 5);
        var pixels = Picture(graph);
        Check(pixels.Any(b => b != 0), "a graph with readings draws");
    }

    private static byte[] Picture(FrameworkElement element)
    {
        element.UpdateLayout();
        var picture = new RenderTargetBitmap(600, 110, 96, 96, PixelFormats.Pbgra32);
        picture.Render(element);
        var pixels = new byte[600 * 110 * 4];
        picture.CopyPixels(pixels, 600 * 4, 0);
        return pixels;
    }

    private static void FrontKey()
    {
        var f8 = new MacroKey(0x42, false);
        var store = new MacroStore();
        store.Upgrade();
        Check(store.BringsToFront(f8) && !store.BringsToFront(new MacroKey(0x43, false)), "F8 brings the app forward to begin with");
        Check(store.UsedBy(f8, store.Menu) is not null && store.UsedBy(f8, nameof(store.FrontKey)) is null,
            "nothing else can take its key");

        var taken = new MacroStore { Defaults = 2, Macros = [new Macro { Name = "Mine", Key = f8 }] };
        taken.Upgrade();
        Check(!taken.FrontKey.IsSet && !taken.BringsToFront(default), "a macro already on F8 keeps it");

        var removed = new MacroStore { FrontKey = default };
        var again = System.Text.Json.JsonSerializer.Deserialize<MacroStore>(System.Text.Json.JsonSerializer.Serialize(removed));
        Check(!again!.FrontKey.IsSet, "a removed key stays removed");

        var config = new Config();
        var (saved, onTop) = (0, (bool?)null);
        var page = new AppPage();
        page.SetupWindow(config, store, () => saved++, () => saved++, on => onTop = on);
        var box = (System.Windows.Controls.CheckBox)page.FindName("OnTopBox");
        Check(config.KeepOnTop && box.IsChecked == true && saved == 0, "the window is kept on top to begin with");
        box.IsChecked = false;
        box.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Check(!config.KeepOnTop && onTop == false && saved == 1, "unticking lets go of the top and is saved");
        var remove = (System.Windows.Controls.Button)page.FindName("FrontRemoveButton");
        remove.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Check(!store.FrontKey.IsSet && saved == 2, "the key can be removed");
    }

    private static async Task Delay()
    {
        using var meter = new UiDelayMeter(Dispatcher.CurrentDispatcher);
        await Task.Delay(200);
        meter.Take();
        Thread.Sleep(300);   // the app busy
        await Task.Delay(100);
        var worst = meter.Take();
        Check(worst is >= 200 and < 1000, $"a freeze shows as one long wait: {worst:0} ms");
        await Task.Delay(100);
        var calm = meter.Take();
        Check(calm < 150, $"and is forgotten once read: {calm:0} ms");
    }
}
