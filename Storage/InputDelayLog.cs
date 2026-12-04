using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>
/// TEMPORARY, for finding why the camera sometimes freezes or snaps. Writes to input-delays.log: your mouse and
/// keys arriving late, movement dropped while a macro holds the mouse, the app being too busy to answer and what
/// it was doing, and what macros did with the mouse. No keys you type, only timings.
/// Nothing is done until <see cref="Start"/>; the file is written from a thread of its own.
/// </summary>
public static class InputDelayLog
{
    /// <summary>Delays shorter than this are not worth writing down.</summary>
    public const int SlowMs = 50;

    private const long MaximumBytes = 2_000_000;
    private const int QuietMs = 200;   // a run of late or dropped events ends after this long without one

    private static readonly object Gate = new();
    private static BlockingCollection<string>? _lines;
    private static Thread? _writer;
    private static volatile string _doing = "";
    private static int _late, _worst, _dropped;
    private static long _lastLate, _firstDropped, _lastDropped;

    public static void Start(Dispatcher ui, string? path = null)
    {
        if (_lines is not null) return;
        var lines = _lines = [];
        var file = path ?? AppFolder.File("input-delays.log");
        _writer = new Thread(() => Work(ui, lines, file)) { IsBackground = true, Name = "input delay log" };
        _writer.Start();
        Note("started");
    }

    public static void Stop()
    {
        var lines = _lines;
        if (lines is null) return;
        Flush(force: true);
        _lines = null;
        lines.CompleteAdding();
        _writer?.Join(1000);
    }

    /// <summary>One line. From any thread, and quick enough for the hooks.</summary>
    public static void Note(string text)
    {
        try { _lines?.Add($"{DateTime.Now:MM-dd HH:mm:ss.fff}  {text}"); }
        catch (InvalidOperationException) { }   // closing
    }

    /// <summary>Names what the UI thread is doing, until disposed.</summary>
    public static Step Doing(string what)
    {
        var step = new Step(_doing);
        _doing = what;
        return step;
    }

    public readonly struct Step(string before) : IDisposable
    {
        public void Dispose() => _doing = before;
    }

    /// <summary>A mouse movement reached the hook this long after it happened.</summary>
    public static void Moved(int lateMs)
    {
        if (_lines is null) return;
        lock (Gate)
        {
            if (lateMs >= SlowMs)
            {
                _late++;
                _worst = Math.Max(_worst, lateMs);
                _lastLate = Environment.TickCount64;
            }
            else if (_late > 0) FlushLate();
        }
    }

    /// <summary>A movement of yours was thrown away because a macro holds the mouse.</summary>
    public static void Dropped()
    {
        if (_lines is null) return;
        lock (Gate)
        {
            _lastDropped = Environment.TickCount64;
            if (_dropped++ == 0) _firstDropped = _lastDropped;
        }
    }

    private static void FlushLate()
    {
        Note($"MOUSE LATE: {_late} movements held up, the worst by {_worst} ms");
        (_late, _worst) = (0, 0);
    }

    private static void Flush(bool force)
    {
        lock (Gate)
        {
            var now = Environment.TickCount64;
            if (_late > 0 && (force || now - _lastLate > QuietMs)) FlushLate();
            if (_dropped > 0 && (force || now - _lastDropped > QuietMs))
            {
                Note($"MOUSE DROPPED: a macro threw away {_dropped} movements over {_lastDropped - _firstDropped} ms");
                _dropped = 0;
            }
        }
    }

    // Writes the lines, and keeps asking the UI thread for an answer to see when it can't give one.
    private static void Work(Dispatcher ui, BlockingCollection<string> lines, string file)
    {
        DispatcherOperation? ping = null;
        var waited = new Stopwatch();
        string? during = null;
        var pausedBefore = TimeSpan.Zero;
        while (!lines.IsCompleted)
        {
            if (lines.TryTake(out var line, 10)) Append(file, line);
            Flush(force: false);
            if (ui.HasShutdownStarted) continue;
            if (ping is null)
            {
                pausedBefore = GC.GetTotalPauseDuration();
                during = null;
                waited.Restart();
                ping = ui.BeginInvoke(DispatcherPriority.Send, () => { });
            }
            else if (ping.Status == DispatcherOperationStatus.Completed)
            {
                if (during is not null)
                    Note($"APP BUSY: {waited.ElapsedMilliseconds} ms, while {during}" +
                         $" (memory clean-up took {(GC.GetTotalPauseDuration() - pausedBefore).TotalMilliseconds:0} ms of it)");
                ping = null;
            }
            else if (during is null && waited.ElapsedMilliseconds >= SlowMs)
                during = _doing.Length > 0 ? _doing : "doing something not named here";
        }
    }

    private static void Append(string file, string line)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            if (File.Exists(file) && new FileInfo(file).Length > MaximumBytes) File.Delete(file);
            File.AppendAllText(file, line + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging must never get in the way.
        }
    }
}
