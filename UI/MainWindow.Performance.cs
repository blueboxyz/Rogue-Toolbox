using System.Windows.Threading;

namespace RogueHelper;

/// <summary>The line in the settings window showing how much processor the app uses.</summary>
public partial class MainWindow
{
    private readonly CpuUsage _cpu = new(Environment.ProcessorCount);
    private readonly ProcessTimes _processTimes = new();
    private readonly DispatcherTimer _cpuTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    private void SetUpPerformance()
    {
        _cpuTimer.Tick += (_, _) => RefreshCpu();
        Loaded += (_, _) => _cpuTimer.Start();
        Closed += (_, _) =>
        {
            _cpuTimer.Stop();
            _processTimes.Dispose();
        };
        RefreshCpu();
    }

    private void RefreshCpu()
    {
        var (used, elapsed) = _processTimes.Read();
        _cpu.Add(used, elapsed, GameWindow.IsFocused() && Listening);
        CpuText.Text = $"CPU used by RogueHelper: {_cpu.Now:0.0} % now  |  {_cpu.Average:0.0} % average since start  |  " +
                       (_cpu.InGame is { } game ? $"{game:0.0} % average in game" : "not measured in game yet");
    }
}
