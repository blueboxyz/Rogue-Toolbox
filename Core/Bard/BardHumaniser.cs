namespace RogueToolbox;

/// <summary>
/// Makes auto bard's mouse look like a person's hand, without missing notes:
/// <list type="bullet">
/// <item>it reacts to a note a quarter of a second or so after it appears (or after the last click), not at the
/// last moment, and makes its way there at a relaxed pace;</item>
/// <item>the path curves, mostly the same way as a wrist turns; a short move with little height to it is almost
/// straight. Each glide either slows down gently onto the note or goes a little past and comes back. A small
/// 8–12 Hz shake rides on it;</item>
/// <item>about half the time it gets there early and rests, perfectly still or creeping a pixel or so; otherwise it
/// times the glide to end just before the beat;</item>
/// <item>it clicks anywhere on the disk, more often towards the middle, a little early or late (a slow drift plus a small difference per
/// note, kept well inside the game's window), holding the button for a varying time.</item>
/// </list>
/// </summary>
/// <summary>The kinds of glide: one that slows down gently onto the note, one that goes past and back.</summary>
public enum BardGlide { EaseOut, Overshoot }

public class BardHumaniser(Random random)
{
    /// <summary>The furthest a click is moved from the right moment, either way.</summary>
    public const double MostOffsetMs = 25;

    /// <summary>An overshoot needs this long, so that the way back is not a snap.</summary>
    public const double OvershootNeedsMs = 260;

    /// <summary>The shortest and longest a glide takes when there is time for it.</summary>
    public const double ShortestGlideMs = 90, LongestGlideMs = 650;

    private double _drift;

    /// <summary>How far off this note's moment the click is, in milliseconds.</summary>
    public double TimingOffsetMs()
    {
        // The drift wanders slowly and is pulled back towards zero.
        _drift = Math.Clamp(_drift * 0.85 + Gaussian() * 3, -8, 8);
        return Math.Clamp(_drift + Gaussian() * 6, -MostOffsetMs, MostOffsetMs);
    }

    /// <summary>Where on a note to aim: anywhere on the disk, more often towards the middle, never at the rim.</summary>
    public (double X, double Y) Spot(BardNote note)
    {
        var angle = random.NextDouble() * 2 * Math.PI;
        var distance = Math.Min(Math.Abs(Gaussian()) * note.Inner * 0.22, note.Inner * 0.5);
        return (note.X + Math.Cos(angle) * distance, note.Y + Math.Sin(angle) * distance);
    }

    /// <summary>How long the button stays down.</summary>
    public int HoldMs() => (int)Math.Clamp(55 + Gaussian() * 14, 28, 95);

    /// <summary>How long the glide from one place to another takes at a relaxed pace, in milliseconds (Fitts's law).</summary>
    public double GlideMs(double fromX, double fromY, double toX, double toY, double targetSize)
    {
        var distance = Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
        if (distance < 2) return 0;
        var fitts = 110 + 85 * Math.Log2(1 + distance / Math.Max(10, targetSize));
        return Math.Clamp(fitts * (0.8 + random.NextDouble() * 0.45), ShortestGlideMs, LongestGlideMs);
    }

    /// <summary>How long after a note appears the hand starts towards it, in milliseconds.</summary>
    public double ReactionMs() => Math.Clamp(240 + Gaussian() * 55, 150, 420);

    /// <summary>How long after a click the hand stays put before going on.</summary>
    public double PauseAfterClickMs() => Math.Clamp(70 + Gaussian() * 35, 15, 160);

    /// <summary>
    /// Whether to get there early and wait on the note, or time the glide to end just before the click, as a
    /// player in the rhythm does.
    /// </summary>
    public bool ArriveJustInTime() => random.NextDouble() < 0.45;

    /// <summary>How long before the click a glide ends, at least.</summary>
    public double SettleMs() => 10 + random.NextDouble() * 25;

    /// <summary>
    /// Where a resting hand slowly creeps to while it waits, from the spot it landed on. Most of the time it stays
    /// perfectly still (0, 0); otherwise a pixel or three, gone over smoothly, never jittering.
    /// </summary>
    public (double X, double Y) Creep()
    {
        if (random.NextDouble() < 0.6) return (0, 0);
        var angle = random.NextDouble() * 2 * Math.PI;
        var distance = 1 + random.NextDouble() * 2;
        return (Math.Cos(angle) * distance, Math.Sin(angle) * distance);
    }

    /// <summary>How long a creep takes from start to end.</summary>
    public double CreepMs() => 250 + random.NextDouble() * 500;

    // Which way this player's wrist tends to bend a stroke: the same way most of the time.
    private readonly int _side = random.Next(2) * 2 - 1;

    /// <summary>Which kind of glide to make. A short hop never overshoots.</summary>
    public BardGlide PickGlide(double distance)
    {
        var roll = random.NextDouble();
        if (distance < 40) return BardGlide.EaseOut;
        return roll < 0.7 ? BardGlide.EaseOut : BardGlide.Overshoot;
    }

    /// <summary>
    /// The points the mouse passes through, each with its time from the start in milliseconds, about one per
    /// <paramref name="stepMs"/>. The last is exactly on the target, at exactly <paramref name="glideMs"/>.
    /// </summary>
    public List<(double Ms, double X, double Y)> Path(double fromX, double fromY, double toX, double toY, double glideMs,
        BardGlide style = BardGlide.EaseOut, double stepMs = 8)
    {
        double dx = toX - fromX, dy = toY - fromY;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var points = new List<(double, double, double)>();
        if (length < 1 || glideMs < stepMs * 2)
        {
            points.Add((glideMs, toX, toY));
            return points;
        }
        double ux = dx / length, uy = dy / length, nx = -uy, ny = ux;

        // Hand tremor: a smooth 8–12 Hz shake, small, fading out before the end.
        var tremorHz = 8 + random.NextDouble() * 4;
        var phase = random.NextDouble() * 2 * Math.PI;
        var tremor = Math.Min(0.8, 0.2 + length * 0.0015);
        var tremorAngle = random.NextDouble() * Math.PI;

        // The bend: a wrist draws arcs, the more so the longer the move and the more height it covers. A short move
        // that is almost level comes out nearly straight.
        var bendSide = random.NextDouble() < 0.8 ? _side : -_side;
        var height = Math.Abs(uy);   // 0 level, 1 straight up or down
        var curviness = Math.Clamp((length - 25) / 200, 0, 1) * (0.3 + 0.7 * height);
        var bend = bendSide * length * curviness * (0.12 + random.NextDouble() * 0.2);

        switch (style)
        {
            case BardGlide.Overshoot when glideMs >= OvershootNeedsMs:
            {
                // Past the target, a little to one side, then an unhurried way back onto it: a third of the time or
                // so, slowing down as it gets there. Too little time for that, and it eases out instead.
                var past = Math.Clamp(length * (0.06 + random.NextDouble() * 0.08), 5, 40);
                var aside = Gaussian() * past * 0.4;
                double overX = toX + ux * past + nx * aside, overY = toY + uy * past + ny * aside;
                var backMs = Math.Clamp(glideMs * (0.3 + random.NextDouble() * 0.12), 100, 200);
                Stroke(fromX, fromY, overX, overY, 0, glideMs - backMs, bend, 0.75);
                Stroke(overX, overY, toX, toY, glideMs - backMs, glideMs, Gaussian() * past * 0.15, 0.8);
                break;
            }
            default:
                // Quick away, then a long gentle slow-down onto the target.
                Stroke(fromX, fromY, toX, toY, 0, glideMs, bend, 0.58);
                break;
        }
        return points;

        void Stroke(double ax, double ay, double bx, double by, double fromMs, double toMs, double bend, double skew)
        {
            double sx = bx - ax, sy = by - ay;
            var span = Math.Sqrt(sx * sx + sy * sy);
            double px = span > 0 ? -sy / span : 0, py = span > 0 ? sx / span : 0;
            var along = 0.35 + random.NextDouble() * 0.3;
            double cx = ax + sx * along + px * bend, cy = ay + sy * along + py * bend;
            var ms = fromMs;
            while (true)
            {
                // Steps are not evenly spaced, as no mouse reports exactly on time.
                ms = Math.Min(toMs, ms + stepMs * (0.75 + random.NextDouble() * 0.5));
                if (toMs - ms < stepMs * 0.5) ms = toMs;   // no tiny last step
                var t = (ms - fromMs) / (toMs - fromMs);
                // Minimum jerk (slow, fast, slow) with time bent: the lower the skew, the earlier the top speed and
                // the longer the slow-down.
                var u = Math.Pow(t, skew);
                var s = u * u * u * (10 - 15 * u + 6 * u * u);
                double x = (1 - s) * (1 - s) * ax + 2 * (1 - s) * s * cx + s * s * bx;
                double y = (1 - s) * (1 - s) * ay + 2 * (1 - s) * s * cy + s * s * by;
                if (ms < glideMs)
                {
                    var shake = tremor * Math.Sin(Math.PI * Math.Min(1, ms / glideMs * 1.25))
                                * Math.Sin(2 * Math.PI * tremorHz * ms / 1000 + phase);
                    x += Math.Cos(tremorAngle) * shake;
                    y += Math.Sin(tremorAngle) * shake;
                }
                else (x, y) = (toX, toY);
                points.Add((ms, x, y));
                if (ms >= toMs) return;
            }
        }
    }

    private double Gaussian()
    {
        // Box–Muller.
        var u = 1 - random.NextDouble();
        var v = random.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }
}
