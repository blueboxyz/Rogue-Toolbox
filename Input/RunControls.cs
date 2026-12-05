using System.Collections.Concurrent;
using System.Diagnostics;

namespace RogueToolbox;

/// <summary>
/// Connects <see cref="RunAssist"/> to the keyboard: hears your keys from the hook and sends its answers, in
/// order, from a thread of their own so the hook is never kept waiting.
/// </summary>
internal sealed class RunControls : IDisposable
{
    // Scan codes, so these are places on the keyboard whatever the layout types there.
    private static readonly Dictionary<int, RunKey> Watched = new()
    {
        [0x11] = RunKey.W, [0x1E] = RunKey.A, [0x1F] = RunKey.S, [0x20] = RunKey.D,
        [0x21] = RunKey.F, [0x10] = RunKey.Q, [0x22] = RunKey.G,
    };
    private const int ArrowUp = 0x48, ArrowDown = 0x50, Space = 0x39;

    private readonly RunAssist _assist = new();
    private readonly InputSender _sender;
    private readonly Func<bool> _mayStart, _mayRun, _spellReady, _attackReady;
    private readonly ClimbWatcher _climb;
    private bool _spaceDown;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly BlockingCollection<RunStep> _queue = [];
    private readonly Thread _worker;
    private int _pending;

    /// <param name="spellReady">A left click now would cast the spell in hand.</param>
    /// <param name="attackReady">A left click now would attack: no spell in hand.</param>
    public RunControls(InputSender sender, RunSettings settings, Func<bool> mayStart, Func<bool> mayRun,
        Func<bool> spellReady, Func<bool> attackReady, ClimbWatcher climb)
    {
        (_sender, _mayStart, _mayRun, _spellReady, _attackReady, _climb) =
            (sender, mayStart, mayRun, spellReady, attackReady, climb);
        Settings = settings;
        _worker = new Thread(Work) { IsBackground = true, Name = "run keys" };
        _worker.Start();
    }

    public RunSettings Settings { get; }

    private bool On => Settings.Directions || Settings.BlockRun || Settings.CastRun || Settings.MoveStack;

    /// <summary>Running, as far as can be told: only followed while one of the running helpers is on.</summary>
    public bool Running => _assist.Running;

    public bool Holding(RunKey key) => _assist.Holding(key);

    private bool Climbing => Settings.PauseClimbing && _climb.Detector.Climbing;

    private bool Allowed => On && !Climbing && _mayRun();

    /// <summary>Asked by the keyboard hook for each of your own key events.</summary>
    /// <returns>True to keep it from the game.</returns>
    public bool Intercept(int scanCode, bool extended, bool down)
    {
        if (extended) return false;
        if (scanCode == Space)
        {
            if (down && !_spaceDown && On && _mayRun()) _climb.Detector.Space(_clock.Elapsed.TotalSeconds);
            _spaceDown = down;
            if (Climbing) Stop();
            return false;
        }
        return Watched.TryGetValue(scanCode, out var key) && Pressed(key, down);
    }

    /// <summary>The same for the left mouse button.</summary>
    public bool InterceptLeft(bool down) => Pressed(RunKey.Click, down);

    /// <summary>The mana shield's F: sent in turn with the running keys, and a run is kept going.</summary>
    public void Shield(bool down)
    {
        Follow();
        var send = new List<RunStep>();
        var mayRun = Allowed;
        if (!mayRun) _assist.Stop(send);
        _assist.ShieldBlock(down, mayRun && _mayStart(), send);
        Queue(send);
    }

    private void Follow()
    {
        _assist.Directions = Settings.Directions;
        (_assist.TapA, _assist.TapS, _assist.TapD) = (Settings.TapA, Settings.TapS, Settings.TapD);
        _assist.BlockRun = Settings.BlockRun;
        _assist.CastRun = Settings.CastRun;
        _assist.MoveStack = Settings.MoveStack;
        _assist.WhenWalking = Settings.WhenWalking;
        _assist.DoubleTapMs = Settings.DoubleTapMs;
    }

    private bool Pressed(RunKey key, bool down)
    {
        Follow();
        _assist.AttackReady = key == RunKey.Click && down && Settings.MoveStack && _attackReady();
        _assist.SpellReady = key == RunKey.Click && down && Settings.CastRun && _spellReady();
        var send = new List<RunStep>();
        // Followed even while switched off, so that what you hold is known when it is switched on.
        var mayRun = Allowed;
        var take = _assist.Key(key, down, _clock.Elapsed.TotalMilliseconds, mayRun && _mayStart(), mayRun,
            Volatile.Read(ref _pending) > 0, send);
        Queue(send);
        return take;
    }

    /// <summary>
    /// Looks out for climbing, and ends the run if the game no longer has the keyboard. Called now and then.
    /// </summary>
    public void Check()
    {
        if (On && Settings.PauseClimbing && _mayRun()) _climb.Refresh(_clock.Elapsed);
        if (_assist.Steering && !Allowed) Stop();
    }

    public void Stop()
    {
        var send = new List<RunStep>();
        _assist.Stop(send);
        Queue(send);
    }

    private void Queue(List<RunStep> steps)
    {
        foreach (var step in steps)
        {
            Interlocked.Increment(ref _pending);
            _queue.Add(step);
        }
    }

    private void Work()
    {
        using var wait = new PreciseWait();
        foreach (var step in _queue.GetConsumingEnumerable())
        {
            if (step.WaitMs > 0) wait.Until(wait.Now + step.WaitMs);
            else if (step.Key == RunKey.Click)
            {
                if (step.Down) _sender.LeftDown();
                else _sender.LeftUp();
            }
            else if (step.Key is RunKey.Up or RunKey.Down)
                _sender.Key(step.Key == RunKey.Up ? ArrowUp : ArrowDown, true, step.Down);
            else _sender.Key(Watched.First(w => w.Value == step.Key).Key, false, step.Down);
            Interlocked.Decrement(ref _pending);
        }
    }

    public void Dispose()
    {
        Stop();   // nothing may be left held
        _queue.CompleteAdding();
        _worker.Join(500);
    }
}
