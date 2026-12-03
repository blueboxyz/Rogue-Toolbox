using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RogueToolbox;

/// <summary>
/// Waits a few milliseconds accurately. Ordinary sleeping comes in steps of about 16ms, which would cap
/// clicking at some 30 a second.
/// </summary>
internal sealed class PreciseWait : IDisposable
{
    private const uint HighResolution = 0x2, AllAccess = 0x1F0003;

    [DllImport("kernel32.dll")] private static extern IntPtr CreateWaitableTimerExW(IntPtr security, IntPtr name, uint flags, uint access);
    [DllImport("kernel32.dll")] private static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr routine, IntPtr argument, bool resume);
    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

    private readonly IntPtr _timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, HighResolution, AllAccess);
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public double Now => _clock.Elapsed.TotalMilliseconds;

    /// <summary>Waits until <see cref="Now"/> reaches the time given.</summary>
    public void Until(double milliseconds)
    {
        var left = milliseconds - Now;
        if (left <= 0) return;
        var due = -(long)(left * 10_000);   // negative: from now, in 100ns
        if (_timer != IntPtr.Zero && SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
            WaitForSingleObject(_timer, 1000);
        else Thread.Sleep((int)Math.Ceiling(left));
    }

    public void Dispose()
    {
        if (_timer != IntPtr.Zero) CloseHandle(_timer);
    }
}
