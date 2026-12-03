using System.Diagnostics;

namespace RogueToolbox;

/// <summary>How long this app has run, and how much processor time it has used in that.</summary>
public sealed class ProcessTimes : IDisposable
{
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly TimeSpan _before;   // already run when this was made

    public ProcessTimes() => _before = DateTime.Now - _process.StartTime;

    public (TimeSpan Used, TimeSpan Elapsed) Read()
    {
        _process.Refresh();
        return (_process.TotalProcessorTime, _before + _clock.Elapsed);
    }

    public void Dispose() => _process.Dispose();
}
