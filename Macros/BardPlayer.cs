using System.Diagnostics;
using System.Windows;

namespace RogueToolbox;

/// <summary>Auto bard's mouse, on screen.</summary>
public interface IBardMouse
{
    Point Cursor { get; }

    void MoveTo(Point screen);

    /// <summary>Clicks where the mouse is, after any move asked for, and returns once the button is up.</summary>
    void Click(int holdMs);
}

/// <summary>
/// Plays the bard song: looks at the game about 60 times a second while switched on, and clicks each note as its
/// ring reaches the rim. The looking has a thread of its own, so the clicks keep their time whatever the window is
/// doing. Humanised, a second thread is the hand: it sets off towards a note soon after it appears, rests on it and
/// clicks on the beat (<see cref="BardHumaniser"/>), while the looking goes on and makes the beat more exact.
/// </summary>
public sealed class BardPlayer : IDisposable
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(16);
    private const int PlainHoldMs = 20;
    private const double GlideStepMs = 8;
    private const double ShortestGlideMs = 80;

    // With no note seen for a while there is no song: looking 20 times a second finds its first note soon enough
    // (a note shows for more than a second before it is due) and costs a third as much.
    private static readonly TimeSpan QuietFrame = TimeSpan.FromMilliseconds(50);
    private const double QuietAfterMs = 2000;
    private double _noteSeenAt = double.MinValue;   // only the looking thread's

    /// <summary>Looks at the game since the app started. Used for testing.</summary>
    public int Looks { get; private set; }

    private readonly Func<Int32Rect> _area;
    private readonly Func<Int32Rect, Picture?> _capture;
    private readonly IBardMouse _mouse;
    private readonly BardSettings _settings;
    private readonly Func<bool> _mayPlay, _holding;
    private readonly BardHumaniser _human;
    private readonly Thread _looker, _hand;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly BardTimer _timer = new();
    private readonly object _gate = new();   // the timer is shared by both threads
    private volatile bool _stopped;
    private volatile bool _handMay;   // set by the looker: switched on, humanised, game in front, key held
    private Int32Rect _lastArea;

    /// <summary>Notes clicked since the app started.</summary>
    public int Clicked { get; private set; }

    /// <param name="area">The game on screen.</param>
    /// <param name="capture">A picture of the whole game, in that area.</param>
    /// <param name="mayPlay">The game is in front and listened to: notes are looked for.</param>
    /// <param name="holding">The hold key, if one is set, is down: notes are clicked. All are asked from the looking thread.</param>
    public BardPlayer(Func<Int32Rect> area, Func<Int32Rect, Picture?> capture, IBardMouse mouse, BardSettings settings,
        Func<bool> mayPlay, Func<bool> holding, Random? random = null)
    {
        (_area, _capture, _mouse, _settings, _mayPlay, _holding) = (area, capture, mouse, settings, mayPlay, holding);
        _human = new BardHumaniser(random ?? new Random());
        _looker = new Thread(Look) { IsBackground = true, Name = "bard player", Priority = ThreadPriority.AboveNormal };
        _hand = new Thread(Hand) { IsBackground = true, Name = "bard hand", Priority = ThreadPriority.AboveNormal };
        _looker.Start();
        _hand.Start();
    }

    private double Ms => _clock.Elapsed.TotalMilliseconds;
    private TimeSpan Now => _clock.Elapsed;

    private void Until(PreciseWait wait, double ms)
    {
        var left = ms - Ms;
        if (left > 0) wait.Until(wait.Now + left);
    }

    private void Look()
    {
        using var wait = new PreciseWait();
        while (!_stopped)
        {
            try
            {
                if (!_settings.Enabled || !_mayPlay())
                {
                    _handMay = false;
                    lock (_gate) _timer.Clear();
                    Thread.Sleep(150);
                    continue;
                }
                var started = Ms;
                LookOnce(wait);
                // About 60 looks a second at most; a slow look goes straight on to the next.
                var every = Ms - _noteSeenAt < QuietAfterMs ? Frame : QuietFrame;
                Until(wait, started + every.TotalMilliseconds);
            }
            catch (Exception ex)
            {
                _handMay = false;
                DiagnosticLog.Problem($"bard player: {ex.GetType().Name}: {ex.Message}");
                lock (_gate) _timer.Clear();
                Thread.Sleep(500);
            }
        }
    }

    private void LookOnce(PreciseWait wait)
    {
        var area = _area();
        var seen = Now;
        List<BardNote> notes;
        using (var picture = _capture(area))
        {
            if (picture is null) return;
            notes = BardNoteFinder.Find(picture);
        }
        Looks++;
        if (notes.Count > 0) _noteSeenAt = Ms;
        var holding = _holding();
        var human = _settings.Humanise;
        lock (_gate)
        {
            _lastArea = area;
            _timer.Offset = TimeSpan.FromMilliseconds(_settings.OffsetMs);
            _timer.Saw(seen, notes);
            // Followed, but let go of when due: letting go of the key stops the clicking at once.
            if (!holding) _timer.Take(Now);
        }
        _handMay = holding && human;
        if (!holding || human) return;

        // Plain: straight onto each note on its moment.
        TimeSpan? next;
        lock (_gate) next = _timer.Next();
        if (next is not { } due || due - Now >= Frame) return;
        Until(wait, due.TotalMilliseconds);
        while (true)
        {
            (BardNote Note, TimeSpan Due)? note;
            lock (_gate) note = _timer.TakeSoonest(Now, Now);
            if (note is not { } n) return;
            _mouse.MoveTo(new Point(area.X + n.Note.X, area.Y + n.Note.Y));
            _mouse.Click(PlainHoldMs);
            Clicked++;
        }
    }

    // The humanised hand: picks the next note, waits as long as a person would before setting off, glides there,
    // rests on it and clicks on the beat.
    private void Hand()
    {
        using var wait = new PreciseWait();
        var lastClick = double.MinValue;
        (int Id, double Start) plan = (0, 0);
        while (!_stopped)
        {
            try
            {
                if (!_handMay)
                {
                    Thread.Sleep(15);
                    continue;
                }
                BardTarget? target;
                lock (_gate) target = _timer.NextTarget(Now);
                if (target is null)
                {
                    Thread.Sleep(8);
                    continue;
                }
                if (plan.Id != target.Id)
                {
                    var reacted = target.FirstSeen.TotalMilliseconds + _human.ReactionMs();
                    var rested = lastClick + _human.PauseAfterClickMs();
                    plan = (target.Id, Math.Max(reacted, rested));
                }
                // Short waits, so a note that turns out to come first is gone to instead.
                if (Ms < plan.Start)
                {
                    Until(wait, Math.Min(plan.Start, Ms + 10));
                    continue;
                }
                if (Go(wait, target)) lastClick = Ms;
            }
            catch (Exception ex)
            {
                DiagnosticLog.Problem($"bard hand: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>Glides to the note, rests on it and clicks. False if it was given up on.</summary>
    private bool Go(PreciseWait wait, BardTarget target)
    {
        Int32Rect area;
        lock (_gate) area = _lastArea;
        var offset = _human.TimingOffsetMs();
        double? ClickAt()
        {
            lock (_gate) return _timer.DueOf(target.Id) is { } due ? due.TotalMilliseconds + offset : null;
        }
        if (ClickAt() is null) return false;

        var note = target.Note;
        var spot = _human.Spot(note);
        var aim = new Point(area.X + spot.X, area.Y + spot.Y);
        var from = _mouse.Cursor;
        var distance = (aim - from).Length;
        var style = _human.PickGlide(distance);
        var settle = _human.SettleMs();
        var glide = _human.GlideMs(from.X, from.Y, aim.X, aim.Y, note.Inner * 2);

        // In the rhythm: set off so the glide ends just before the beat, rather than getting there early.
        if (_human.ArriveJustInTime())
            while (ClickAt() is { } soon && soon - settle - glide > Ms)
            {
                if (!_handMay) return false;
                Until(wait, Math.Min(soon - settle - glide, Ms + 10));
            }
        if (ClickAt() is not { } latest) return false;
        // Short of time, it still glides rather than jump: a click a little late is far less odd than a cursor
        // that teleports, and the game allows some lateness.
        glide = Math.Max(Math.Min(glide, latest - settle - Ms), Math.Min(glide, ShortestGlideMs));
        if (glide >= GlideStepMs * 2)
        {
            var start = Ms;
            foreach (var (ms, x, y) in _human.Path(from.X, from.Y, aim.X, aim.Y, glide, style, GlideStepMs))
            {
                Until(wait, start + ms);
                if (!_handMay || ClickAt() is null) return false;
                _mouse.MoveTo(new Point(x, y));
            }
        }
        else _mouse.MoveTo(aim);

        // Resting on the note until the beat, which gets more exact as more of the ring is seen: still, or creeping
        // smoothly a pixel or so, moved only when it reaches the next whole pixel.
        var creep = _human.Creep();
        var creepMs = _human.CreepMs();
        var restStart = Ms;
        var shown = (X: Math.Round(aim.X), Y: Math.Round(aim.Y));
        while (true)
        {
            if (!_handMay || ClickAt() is not { } at) return false;
            if (Ms >= at) break;
            if (creep != (0, 0))
            {
                var done = Math.Min(1, (Ms - restStart) / creepMs);
                done = done * done * (3 - 2 * done);
                var now = (X: Math.Round(aim.X + creep.X * done), Y: Math.Round(aim.Y + creep.Y * done));
                if (now != shown)
                {
                    shown = now;
                    _mouse.MoveTo(new Point(now.X, now.Y));
                }
            }
            Until(wait, Math.Min(at, Ms + 5));
        }

        TimeSpan? following;
        lock (_gate)
        {
            _timer.MarkClicked(target.Id);
            following = _timer.NextTarget(Now)?.Due;
        }
        // Let go in time to reach the next note.
        var hold = _human.HoldMs();
        if (following is { } next) hold = (int)Math.Max(15, Math.Min(hold, next.TotalMilliseconds - Ms - 45));
        _mouse.Click(hold);
        Clicked++;
        return true;
    }

    public void Dispose()
    {
        _stopped = true;
        _handMay = false;
        _looker.Join(500);
        _hand.Join(500);
    }
}
