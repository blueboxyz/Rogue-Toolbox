namespace RogueToolbox;

/// <summary>The keys running is about, and the two arrow keys used to steer a run.</summary>
public enum RunKey { W, A, S, D, F, Q, G, Up, Down, Click }   // Click: the left mouse button

/// <summary>A key to press or let go, or (with WaitMs above zero) a pause.</summary>
public record struct RunStep(RunKey Key, bool Down, int WaitMs = 0);

/// <summary>
/// Running in any direction (double tap A, S or D) and keeping a run while blocking. The method is the one in
/// Super Gaian's Rogue Lineage Assist Tool (MIT, see THIRD-PARTY-LICENSES.md): the game only runs forward, with
/// W held after a double tap. So W stays held for the game, a tap of the up arrow (which the game treats as the
/// same control) stops the forward movement without ending the run, and the arrows then steer.
/// No Windows or UI code: it is told what you press and answers what to send.
/// </summary>
public class RunAssist
{
    public const int SideTapMs = 250;      // two presses of A, S or D this close together start a run, to begin with
    public const int ForwardTapMs = 400;   // two presses of W this close together are the game's own run

    private readonly HashSet<RunKey> _held = [];    // what your fingers are on
    private readonly HashSet<RunKey> _game = [];    // what the game believes is down
    private readonly HashSet<RunKey> _taken = [];   // your presses that were kept from the game
    private readonly Dictionary<RunKey, double> _pressedAt = [];
    private bool _forward;   // running forward the game's own way
    private bool _steered;   // running with W held for you
    private List<RunStep> _send = [];

    /// <summary>Double tap A, S or D to run that way.</summary>
    public bool Directions { get; set; }

    /// <summary>Which of the three a double tap starts a run with.</summary>
    public bool TapA { get; set; } = true;
    public bool TapS { get; set; } = true;
    public bool TapD { get; set; } = true;

    /// <summary>Pressing block while running keeps you running.</summary>
    public bool BlockRun { get; set; }

    /// <summary>Casting while running keeps you running.</summary>
    public bool CastRun { get; set; }

    /// <summary>Attacking with M1 while running keeps you running.</summary>
    public bool MoveStack { get; set; }

    /// <summary>Block and cast runs whenever W is held, running or not.</summary>
    public bool WhenWalking { get; set; }

    public int DoubleTapMs { get; set; } = SideTapMs;

    /// <summary>A left click now would cast a held spell.</summary>
    public bool SpellReady { get; set; }

    /// <summary>A left click now would attack: in the game, with no spell in hand.</summary>
    public bool AttackReady { get; set; }

    /// <summary>Running, forward or steered, as far as can be told from your keys.</summary>
    public bool Running => _steered || (_forward && _held.Contains(RunKey.W));

    public bool Holding(RunKey key) => _held.Contains(key);

    /// <summary>A run is being steered with the arrows.</summary>
    public bool Steering => _steered;

    /// <summary>One of your own presses or releases (key repeats included).</summary>
    /// <param name="mayStart">In the game and able to run: a new run may begin.</param>
    /// <param name="mayRun">The game still has the keyboard: a run may go on.</param>
    /// <param name="busy">Earlier keys are still being sent, so this one must wait its turn.</param>
    /// <param name="send">Filled with what to send.</param>
    /// <returns>True to keep this event from the game.</returns>
    public bool Key(RunKey key, bool down, double nowMs, bool mayStart, bool mayRun, bool busy, List<RunStep> send)
    {
        _send = send;
        if (!mayRun) Stop(send);

        if (down && _held.Contains(key))   // auto-repeat
            return _taken.Contains(key) || (_steered && key is RunKey.W or RunKey.S);

        bool take;
        if (down)
        {
            _held.Add(key);
            var since = nowMs - _pressedAt.GetValueOrDefault(key, double.NegativeInfinity);
            _pressedAt[key] = nowMs;
            take = mayRun && Pressed(key, since, mayStart);
            if (take) _taken.Add(key);
        }
        else
        {
            _held.Remove(key);
            take = Released(key, mayStart, mayRun);
        }

        if (take) return true;
        if (busy && mayRun)
        {
            // Sent after what is still queued, or it would arrive first.
            Send(key, down);
            if (down) _taken.Add(key);
            return true;
        }
        if (down) _game.Add(key);
        else _game.Remove(key);
        return false;
    }

    /// <summary>
    /// The block key pressed or let go by the app itself, for the mana shield. A run would end with it (and with
    /// the shield's G tap just before), so the run is started again the same way as for your own F.
    /// </summary>
    /// <param name="mayStart">In the game and able to run: walking may become a run.</param>
    public void ShieldBlock(bool down, bool mayStart, List<RunStep> send)
    {
        _send = send;
        if (!down)
        {
            Send(RunKey.F, false);
            return;
        }
        var walking = BlockRun && WhenWalking && mayStart && _held.Contains(RunKey.W);
        if (!Running && !walking)
        {
            Send(RunKey.F, true);
            return;
        }
        Wait(15);   // the G tap has only just been let go
        Interrupt(RunKey.F);
    }

    /// <summary>Ends any run and lets go of everything held for you.</summary>
    public void Stop(List<RunStep> send)
    {
        _send = send;
        foreach (var key in _game.ToList())
            if (key is RunKey.Up or RunKey.Down || !_held.Contains(key) || (_steered && key == RunKey.W)) Send(key, false);
        _taken.Clear();
        _forward = _steered = false;
    }

    private bool Pressed(RunKey key, double since, bool mayStart)
    {
        if (_steered)
        {
            switch (key)
            {
                // The game may have stopped the run without anything here showing it (a hit, a skill, a charge):
                // your own double tap of W starts it afresh instead of being taken for steering.
                case RunKey.W when mayStart && since <= ForwardTapMs:
                    Restart();
                    return true;
                case RunKey.W or RunKey.S:
                    Steer();
                    return true;
                case RunKey.F when BlockRun:
                case RunKey.Click when (CastRun && SpellReady) || (MoveStack && AttackReady):
                    Interrupt(key);
                    return true;
                case RunKey.Q or RunKey.G:   // a dash, or charging mana, ends the run
                    EndRun();
                    Wait(15);
                    Send(key, true);
                    return true;
                default:
                    Steer();
                    return false;
            }
        }

        var running = _forward && _held.Contains(RunKey.W);
        var forwards = running || (WhenWalking && _held.Contains(RunKey.W));
        var tappedTwice = since <= DoubleTapMs && !_held.Contains(RunKey.W) && !_held.Contains(RunKey.F);
        switch (key)
        {
            case RunKey.W:
                _forward = since <= ForwardTapMs;
                return false;
            case RunKey.S when Directions && mayStart && running:
                BeginSteering(40);
                return true;
            case RunKey.S when Directions && TapS && mayStart && tappedTwice:
                StartRun();
                return true;
            case RunKey.A when Directions && TapA && mayStart && tappedTwice:
            case RunKey.D when Directions && TapD && mayStart && tappedTwice:
                StartRun();
                return false;   // A and D themselves go to the game as they are
            case RunKey.F when BlockRun && mayStart && forwards:
            case RunKey.Click when ((CastRun && SpellReady) || (MoveStack && AttackReady)) && mayStart && forwards:
                Interrupt(key);
                return true;
            default:
                return false;
        }
    }

    private bool Released(RunKey key, bool mayStart, bool mayRun)
    {
        if (_taken.Remove(key))
        {
            if (_game.Contains(key) && !(_steered && key == RunKey.W)) Send(key, false);
            if (_steered) Steer();
            return true;
        }
        if (_steered)
        {
            // W stays down for the game while the run goes on.
            var keep = key == RunKey.W;
            Steer();
            return keep;
        }
        if (key != RunKey.W) return false;

        var running = _forward;
        _forward = false;
        // Letting go of W while running, with another direction held: carry on running that way.
        if (!running || !Directions || !mayStart || !mayRun
            || !(_held.Contains(RunKey.A) || _held.Contains(RunKey.S) || _held.Contains(RunKey.D))) return false;
        BeginSteering(40);
        return true;
    }

    /// <summary>The game's own run is a double tap of W, so make one.</summary>
    private void StartRun()
    {
        if (_held.Contains(RunKey.S)) Send(RunKey.Down, true);
        Send(RunKey.W, true);
        Send(RunKey.W, false);
        Wait(10);
        Send(RunKey.W, true);
        BeginSteering(10);
    }

    private void Restart()
    {
        Hold(RunKey.Up, false);
        Hold(RunKey.Down, false);
        Hold(RunKey.W, false);
        Wait(10);
        StartRun();
    }

    private void BeginSteering(int tapMs)
    {
        _steered = true;
        _forward = false;
        if (_game.Contains(RunKey.S)) Send(RunKey.S, false);
        // Pressing and letting go of the up arrow stops the forward movement; W is still down, so the run is on.
        Send(RunKey.Up, true);
        Wait(tapMs);
        Send(RunKey.Up, false);
        Steer();
    }

    private void Steer()
    {
        bool w = _held.Contains(RunKey.W), s = _held.Contains(RunKey.S);
        if (!w && !s && !_held.Contains(RunKey.A) && !_held.Contains(RunKey.D))
        {
            EndRun();
            return;
        }
        Hold(RunKey.Up, w && !s);
        Hold(RunKey.Down, s && !w);
    }

    /// <summary>Back to plain keys, matching what you hold.</summary>
    private void EndRun()
    {
        _steered = false;
        Hold(RunKey.Up, false);
        Hold(RunKey.Down, false);
        // Always let go of W first: pressed again, it moves you forward again.
        Hold(RunKey.W, false);
        Hold(RunKey.W, _held.Contains(RunKey.W));
        Hold(RunKey.S, _held.Contains(RunKey.S));
    }

    /// <summary>
    /// The game won't block or cast and keep running: stop, press it (F or the mouse button), and start running
    /// again.
    /// </summary>
    private void Interrupt(RunKey press)
    {
        Send(RunKey.W, false);
        Send(RunKey.W, true);
        Send(RunKey.W, false);
        Wait(1);
        Send(press, true);
        Wait(10);
        Send(RunKey.W, true);
        if (!_steered)
        {
            _forward = true;
            return;
        }

        if (!_held.Contains(RunKey.W))
        {
            Send(RunKey.Up, true);
            Wait(10);
            Send(RunKey.Up, false);
        }
        if (_game.Contains(RunKey.Down))
        {
            Send(RunKey.Down, false);
            Wait(15);
            Send(RunKey.Down, true);
        }
    }

    private void Hold(RunKey key, bool down)
    {
        if (_game.Contains(key) != down) Send(key, down);
    }

    private void Send(RunKey key, bool down)
    {
        _send.Add(new RunStep(key, down));
        if (down) _game.Add(key);
        else _game.Remove(key);
    }

    private void Wait(int milliseconds) => _send.Add(new RunStep(default, false, milliseconds));
}
