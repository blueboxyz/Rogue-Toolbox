using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using RogueToolbox;
using static Support;

// Tests quick|pictures|all <project folder>      Tests frames <video> <output folder> <from,to,count>      Tests bard <folder of frames>      Tests bench|macrotime <project folder>
var mode = args.Length > 0 ? args[0] : "quick";
var project = args.Length > 1 && mode is not ("frames" or "manaread" or "bard") ? args[1] : Directory.GetCurrentDirectory();
PictureFolder = Path.Combine(project, "tests", "data") + Path.DirectorySeparatorChar;

// Each group has its own time limit, in seconds: a stuck one ends the run instead of hanging it.
(string Name, int Limit, Func<Task> Run)[] quick =
[
    ("tracker", 20, Sync(TrackerTests.Run)),
    ("class and race", 20, Sync(ClassTests.Run)),
    ("blocking", 20, Sync(BlockingTests.Run)),
    ("session", 20, Sync(SessionTests.Run)),
    ("small fixes", 20, Sync(SmallFixTests.Run)),
    ("screen copy", 20, CaptureTests.Run),
    ("mana", 20, Sync(ManaTests.Run)),
    ("cpu", 20, Sync(CpuTests.Run)),
    ("performance and front key", 20, PerformanceTests.Run),
    ("crash guard and hooks", 20, Sync(CrashTests.Run)),
    ("input delay log", 20, Sync(InputDelayTests.Run)),
    ("sending input", 20, Sync(SenderTests.Run)),
    ("sharing", 30, SharingTests.Run),
    ("running", 20, Sync(RunTests.Run)),
    ("mana shield", 20, ShieldTests.Run),
    ("auto bard", 40, BardTests.Run),
    ("anti backfire", 20, Sync(BackfireTests.Run)),
    ("g tapping", 20, ChargeTests.Run),
    ("update", 30, UpdateTests.Run),
    ("rename", 20, Sync(RenameTests.Run)),
    ("change log", 20, Sync(ChangeLogTests.Run)),
    ("macros", 30, MacroTests.Run),
    ("auto clicker", 40, ClickerTests.Run),
    ("windows", 30, Sync(WindowTests.Run)),
];
(string Name, int Limit, Func<Task> Run)[] pictures =
[
    ("hotbar", 60, HotbarTests.Run),
    ("resolutions", 90, () => ResolutionTests.Run(Shot(), Database(), Check)),
    ("sparse hotbar", 60, Sync(() => SparseTests.Run(Shot(), Check))),
    ("inventory", 60, () => InventoryTests.Run(Database(), Check)),
    ("menu button", 30, MenuTests.Run),
    ("health bar", 30, Sync(HealthTests.Run)),
    ("bard notes", 30, Sync(BardPictureTests.Run)),
];

var thread = new Thread(() =>
{
    var dispatcher = Dispatcher.CurrentDispatcher;
    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
    dispatcher.BeginInvoke(async () =>
    {
        try
        {
            if (mode == "frames") await VideoFrames.Run(args[1], args[2], args[3]);
            else if (mode == "bard") BardReadings.Run(args[1], args.Length > 2 ? args[2] : null);
            else if (mode == "manaread") ManaReadings.Run(args[1], args.Length > 2 ? args[2] : null);
            else if (mode == "bench") Benchmark.Run();
            else if (mode == "macrotime") await MacroTiming.Run();
            else
                foreach (var group in mode == "pictures" ? pictures : mode == "all" ? [.. quick, .. pictures] : quick)
                    await RunGroup(group.Name, group.Limit, group.Run);
        }
        catch (Exception ex)
        {
            Check(false, ex.ToString());
        }
        dispatcher.InvokeShutdown();
    });
    Dispatcher.Run();
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();
Console.WriteLine($"{Passed} passed, {Failed} failed, {Known} known");
return Failed == 0 ? 0 : 1;

async Task RunGroup(string name, int limit, Func<Task> run)
{
    Console.WriteLine(name);
    using var watchdog = new Timer(_ =>
    {
        Console.WriteLine($"  TIMEOUT: \"{name}\" took more than {limit}s");
        Environment.Exit(2);
    }, null, TimeSpan.FromSeconds(limit), Timeout.InfiniteTimeSpan);
    try
    {
        await run();
    }
    catch (Skipped skipped)
    {
        Console.WriteLine("  skipped: " + skipped.Message);
    }
    catch (Exception ex)
    {
        Check(false, $"{name} crashed: {ex}");
    }
}

static Func<Task> Sync(Action run) => () =>
{
    run();
    return Task.CompletedTask;
};

static BitmapImage Shot() => new(new Uri(Picture("1.png")));
