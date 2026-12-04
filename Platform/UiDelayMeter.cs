using System.Diagnostics;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>
/// How long the app's own thread takes to get to something: asked 20 times a second from another thread, keeping
/// the longest wait. A freeze shows as one long wait.
/// </summary>
public sealed class UiDelayMeter : IDisposable
{
    private const int EveryMs = 50;

    private readonly Dispatcher _ui;
    private readonly Timer _timer;
    private int _waiting;      // one question at a time
    private double _worstMs;   // only touched on the UI thread

    public UiDelayMeter(Dispatcher ui)
    {
        _ui = ui;
        _timer = new Timer(_ => Ask(), null, EveryMs, EveryMs);
    }

    private void Ask()
    {
        if (_ui.HasShutdownStarted || Interlocked.Exchange(ref _waiting, 1) == 1) return;
        var asked = Stopwatch.GetTimestamp();
        _ui.BeginInvoke(DispatcherPriority.Send, () =>
        {
            _worstMs = Math.Max(_worstMs, Stopwatch.GetElapsedTime(asked).TotalMilliseconds);
            Interlocked.Exchange(ref _waiting, 0);
        });
    }

    /// <summary>The longest wait since the last call. Only from the UI thread.</summary>
    public double Take()
    {
        var worst = _worstMs;
        _worstMs = 0;
        return worst;
    }

    public void Dispose() => _timer.Dispose();
}
