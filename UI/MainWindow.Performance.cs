using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>The Performance page: the processor use in words, and the two graphs.</summary>
public partial class MainWindow
{
    private readonly CpuUsage _cpu = new(Environment.ProcessorCount);
    private readonly CpuUsage _cpuStretch = new(Environment.ProcessorCount);   // between two points of the graph
    private readonly ProcessTimes _processTimes = new();
    private readonly PerformanceHistory _history = new();
    // Short stretches, or a spike would be averaged away.
    private readonly DispatcherTimer _cpuTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private UiDelayMeter? _delays;
    private TimeSpan _cpuShownAt;

    private void SetUpPerformance()
    {
        _cpuTimer.Tick += (_, _) =>
        {
            using (InputDelayLog.Doing("measuring the processor use")) RefreshCpu();
        };
        Loaded += (_, _) =>
        {
            _delays = new UiDelayMeter(Dispatcher);
            var (used, elapsed) = _processTimes.Read();
            _cpuStretch.Add(used, elapsed, false);   // the start-up is not part of the first point
            _cpuTimer.Start();
        };
        Performance.IsVisibleChanged += (_, _) => Performance.ShowHistory(_history);
        Closed += (_, _) =>
        {
            _cpuTimer.Stop();
            _delays?.Dispose();
            _processTimes.Dispose();
        };
        ShowCpu(_processTimes.Read());
    }

    private void RefreshCpu()
    {
        var times = _processTimes.Read();
        var inGame = GameWindow.IsFocused() && Listening;
        _cpuStretch.Add(times.Used, times.Elapsed, inGame);
        _history.Add(new PerformanceSample(times.Elapsed, _cpuStretch.Now, _delays?.Take() ?? 0, inGame));
        if (times.Elapsed - _cpuShownAt >= TimeSpan.FromSeconds(1)) ShowCpu(times);
        Performance.ShowHistory(_history);
    }

    private void ShowCpu((TimeSpan Used, TimeSpan Elapsed) times)
    {
        _cpuShownAt = times.Elapsed;
        _cpu.Add(times.Used, times.Elapsed, GameWindow.IsFocused() && Listening);
        Performance.ShowCpu($"Used by Rogue Toolbox: {_cpu.Now:0.0} % now  |  {_cpu.Average:0.0} % average since start  |  " +
                       (_cpu.InGame is { } game ? $"{game:0.0} % average in game" : "not measured in game yet"));
    }
}
