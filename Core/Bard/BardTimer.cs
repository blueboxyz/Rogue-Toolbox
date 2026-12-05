namespace RogueToolbox;

/// <summary>A note to move to: which one, where, when it showed up, and its moment.</summary>
public sealed record BardTarget(int Id, BardNote Note, TimeSpan FirstSeen, TimeSpan Due);

/// <summary>
/// Follows the bard song's notes from look to look and says when each is to be clicked: when its shrinking ring
/// reaches the rim. The ring shrinks at a steady pace, so that moment is worked out from the sizes seen so far,
/// before the ring gets too close to the rim to be seen.
/// </summary>
public class BardTimer
{
    /// <summary>The ring shrinks by about this much of the note's size a second (measured in a recording).</summary>
    public const double UsualShrink = 0.6;

    /// <summary>The ring's size, as a share of the rim's, at the moment to click.</summary>
    public double HitAt { get; set; } = 1.0;

    /// <summary>Added to every click time: negative clicks earlier.</summary>
    public TimeSpan Offset { get; set; }

    private sealed class Track(BardNote note, TimeSpan seen, int id)
    {
        public readonly int Id = id;
        public readonly TimeSpan FirstSeen = seen;
        public double X = note.X, Y = note.Y, Inner = note.Inner;
        public readonly List<double> Outers = [];   // filled in by the sighting that made it, like every other
        public readonly List<(double T, double Ring)> Rings = [];
        public TimeSpan LastSeen = seen;
        public bool Clicked;
        public double Outer => Outers.Order().ElementAt(Outers.Count / 2);
    }

    private readonly List<Track> _tracks = [];
    private int _lastId;

    /// <summary>How long a note may go unseen before it is forgotten.</summary>
    private static readonly TimeSpan Forget = TimeSpan.FromSeconds(0.6);

    /// <summary>A note this far past its moment is let go: the game has counted it missed.</summary>
    private static readonly TimeSpan TooLate = TimeSpan.FromSeconds(0.2);

    public int Following => _tracks.Count;

    /// <summary>Tells it what one look showed.</summary>
    public void Saw(TimeSpan now, IEnumerable<BardNote> notes)
    {
        foreach (var note in notes)
        {
            var track = _tracks.Where(t => Same(t, note)).MinBy(t => Gap(t, note));
            if (track is null) _tracks.Add(track = new Track(note, now, ++_lastId));
            track.LastSeen = now;
            // Its place from the first sightings: once the ring touches the rim, readings of it get worse.
            if (track.Outers.Count < 6)
            {
                var n = track.Outers.Count;
                track.X = (track.X * n + note.X) / (n + 1);
                track.Y = (track.Y * n + note.Y) / (n + 1);
            }
            if (track.Outers.Count < 15) track.Outers.Add(note.Outer);
            if (note.Approach is { } ring && ring > note.Outer * 1.04) track.Rings.Add((now.TotalSeconds, ring));
        }
        _tracks.RemoveAll(t => now - t.LastSeen > Forget || (t.Clicked && now - t.LastSeen > TooLate));
    }

    /// <summary>When a note is to be clicked, or null when that can't be told yet.</summary>
    private TimeSpan? Due(Track track)
    {
        // Three readings of a ring that really shrinks: anything round on screen could give one or two.
        if (track.Rings.Count < 3) return null;
        var outer = track.Outer;
        var target = outer * HitAt;
        double speed;
        var (first, last) = (track.Rings[0], track.Rings[^1]);
        if (first.Ring - last.Ring < outer * 0.02) return null;
        if (track.Rings.Count >= 4 && last.T - first.T >= 0.15)
        {
            // A straight line through the sizes seen; a pace far from the usual one is a bad reading.
            var mt = track.Rings.Average(r => r.T);
            var mr = track.Rings.Average(r => r.Ring);
            var slope = track.Rings.Sum(r => (r.T - mt) * (r.Ring - mr)) / track.Rings.Sum(r => (r.T - mt) * (r.T - mt));
            speed = -slope;
            if (speed < outer * UsualShrink * 0.5 || speed > outer * UsualShrink * 2) speed = outer * UsualShrink;
            return TimeSpan.FromSeconds(mt + (mr - target) / speed) + Offset;
        }
        // Too little seen for a line: the usual pace from the last size.
        speed = outer * UsualShrink;
        return TimeSpan.FromSeconds(last.T + (last.Ring - target) / speed) + Offset;
    }

    /// <summary>The notes to click now, earliest first, each once. Marks them clicked.</summary>
    public List<(double X, double Y)> Take(TimeSpan now)
    {
        var taken = new List<(double, double)>();
        while (TakeSoonest(now, now) is { } note) taken.Add((note.Note.X, note.Note.Y));
        return taken;
    }

    /// <summary>
    /// The earliest note due by <paramref name="before"/>, marked clicked, with its moment. One the game has
    /// already counted missed is passed over. Null when there is none.
    /// </summary>
    public (BardNote Note, TimeSpan Due)? TakeSoonest(TimeSpan now, TimeSpan before)
    {
        while (true)
        {
            Track? soonest = null;
            var at = TimeSpan.MaxValue;
            foreach (var track in _tracks)
                if (!track.Clicked && Due(track) is { } when && when <= before && when < at)
                    (soonest, at) = (track, when);
            if (soonest is null) return null;
            soonest.Clicked = true;
            if (now - at > TooLate) continue;
            return (new BardNote(soonest.X, soonest.Y, soonest.Inner, soonest.Outer, null), at);
        }
    }

    /// <summary>The next moment a note is due, for waiting just that long.</summary>
    public TimeSpan? Next() =>
        _tracks.Where(t => !t.Clicked).Select(Due).Where(d => d is not null).Min();

    public void Clear() => _tracks.Clear();

    /// <summary>
    /// The earliest note not clicked yet whose moment is known, for a hand that moves to it ahead of time; null
    /// when there is none. Notes the game has already counted missed are let go of.
    /// </summary>
    public BardTarget? NextTarget(TimeSpan now)
    {
        Track? soonest = null;
        var at = TimeSpan.MaxValue;
        foreach (var track in _tracks)
            if (!track.Clicked && Due(track) is { } when && when < at)
                (soonest, at) = (track, when);
        if (soonest is null) return null;
        if (now - at > TooLate)
        {
            soonest.Clicked = true;
            return NextTarget(now);
        }
        return new BardTarget(soonest.Id, new BardNote(soonest.X, soonest.Y, soonest.Inner, soonest.Outer, null), soonest.FirstSeen, at);
    }

    /// <summary>A note's moment as now worked out: it gets more exact as more of the ring is seen. Null once it is gone or clicked.</summary>
    public TimeSpan? DueOf(int id) => _tracks.FirstOrDefault(t => t.Id == id) is { Clicked: false } track ? Due(track) : null;

    public void MarkClicked(int id)
    {
        if (_tracks.FirstOrDefault(t => t.Id == id) is { } track) track.Clicked = true;
    }

    private static bool Same(Track track, BardNote note) =>
        Gap(track, note) < track.Inner * 0.35 && Math.Abs(note.Inner - track.Inner) < track.Inner * 0.25;

    private static double Gap(Track track, BardNote note) => Math.Sqrt((track.X - note.X) * (track.X - note.X) + (track.Y - note.Y) * (track.Y - note.Y));
}
