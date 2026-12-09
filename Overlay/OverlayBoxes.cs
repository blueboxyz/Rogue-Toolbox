using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace RogueToolbox;

public enum BoxStyle
{
    /// <summary>A draining bar over a slot: Color is the fill.</summary>
    Slot,
    /// <summary>The same for a snap cast: striped, so it can't be mistaken for anything else.</summary>
    Snap,
    /// <summary>A parchment tag with a small draining bar: Color is its diamond and bar.</summary>
    Tag,
    /// <summary>The tag of a snap cooldown, striped.</summary>
    SnapTag,
    /// <summary>A line-up outline.</summary>
    Outline,
    /// <summary>A casting range on the mana bar: Color is the see-through fill.</summary>
    Mana,
    /// <summary>The frame around the whole mana bar.</summary>
    ManaFrame,
    /// <summary>Another player's name and health bar: Part is the health.</summary>
    Ally,
    /// <summary>What you could sell for, in green beside the silver counter.</summary>
    Worth,
}

/// <summary>One thing to draw on screen.</summary>
/// <remarks>
/// Scale is the game interface's size relative to usual: text and lines are drawn to match. Part is how much
/// of a timer is still to go, which is how full its bar is.
/// </remarks>
public record SlotBox(Int32Rect Rect, string Label, BoxStyle Style, Color Color = default, double Scale = 1, double Part = 1);

/// <summary>Which timers to draw. Hidden ones are still tracked.</summary>
/// <remarks>
/// OneSnap: the shared snap cooldown as a single tag above the hotbar, not on every spell.
/// Size: your own choice for the tags and the seconds; 1 is as usual. The bars themselves stay on their slots.
/// </remarks>
public record TimerView(bool Cooldowns = true, bool Snaps = true, bool OneSnap = false, Func<string, bool>? Move = null,
    double Size = 1)
{
    /// <summary>False for a move whose race or class timer is switched off.</summary>
    public bool Wants(string move) => Move?.Invoke(move) != false;
}

/// <summary>Decides what the overlay draws and where.</summary>
public static class OverlayBoxes
{
    private const int TagWidth = 62, TagHeight = 17, TagGap = 2;
    private const int Clearance = 24;   // leaves the key number above each slot visible

    // The health bar sits just above the middle of the hotbar: its half width, and the height above the slots
    // that clears it and the character's name.
    private const int HealthHalfWidth = 215, HealthClearance = 88;

    // See-through enough that the move's name can still be made out.
    private static readonly Color Red = Color.FromArgb(180, 150, 28, 22);
    private static readonly Color Amber = Color.FromArgb(185, 190, 120, 20);
    private static readonly Color Green = Color.FromArgb(170, 52, 120, 40);
    private static readonly Color Grey = Color.FromArgb(175, 105, 105, 100);
    private static readonly Color SnapBlue = Color.FromArgb(190, 40, 70, 190);

    // Colour per charge, and for hidden right-click timers.
    private static readonly Dictionary<string, Color> Diamonds = new()
    {
        ["thunder"] = Color.FromRgb(227, 181, 30),
        ["white fire"] = Color.FromRgb(255, 255, 255),
        ["flame"] = Color.FromRgb(210, 105, 30),
        ["ice"] = Color.FromRgb(47, 120, 196),
        ["fallen lightning"] = Color.FromRgb(227, 181, 30),
        ["darkflame burst"] = Color.FromRgb(120, 50, 150),
        ["impure crystal"] = Color.FromRgb(30, 140, 130),
        ["m2"] = Color.FromRgb(190, 120, 20),
        ["snap"] = Color.FromRgb(40, 70, 190),
    };

    public static List<SlotBox> Build(Int32Rect[] slots, string[] keyNames, Profile profile,
        CooldownTracker tracker, TimeSpan now, bool align, bool showSeconds = false, TimerView? view = null)
    {
        view ??= new TimerView();
        var boxes = new List<SlotBox>();
        var scale = ScaleOf(slots);
        int Px(int usual) => (int)Math.Round(usual * scale);
        // A tag over a slot only has the room up to its neighbour's; the rest of it grows or shrinks freely.
        var big = scale * view.Size;
        var starts = slots.Where(s => s.Width > 0).Select(s => s.X).Order().ToList();
        var room = starts.Zip(starts.Skip(1), (a, b) => b - a - Px(TagGap)).Where(w => w > 0).DefaultIfEmpty(int.MaxValue).Min();
        var tagWidth = (int)Math.Round(TagWidth * big);
        if (view.Size > 1) tagWidth = Math.Max(Px(TagWidth), Math.Min(tagWidth, room));
        var tagScale = Math.Min(big, tagWidth / (double)TagWidth * 1.25);
        var tagHeight = (int)Math.Round(TagHeight * tagScale);
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if (slot.Width == 0) continue;   // this slot is not on the hotbar right now
            var move = profile.MoveInSlot(i);
            if (move is not null && !view.Wants(move.Name)) move = null;
            var timer = move is null ? null : tracker.SlotStatus(move, now);
            if (timer is not null && Wanted(timer, view)) boxes.Add(TimerBox(slot, timer, big, showSeconds));
            else if (align) boxes.Add(new SlotBox(slot, keyNames[i], BoxStyle.Outline, Scale: scale));

            if (move is null) continue;

            var row = 0;
            foreach (var extra in tracker.RowTimers(move, now))
            {
                if (!(extra.Tag == "snap" ? view.Snaps : view.Cooldowns) || (view.OneSnap && extra.Shared)) continue;
                row++;
                var left = slot.X + (slot.Width - tagWidth) / 2;
                var rect = new Int32Rect(left, TagBase(slots, slot, left, tagWidth, scale) - row * (tagHeight + Px(TagGap)),
                    tagWidth, tagHeight);
                boxes.Add(new SlotBox(rect, showSeconds ? Seconds(extra.Left) : "", extra.Tag == "snap" ? BoxStyle.SnapTag : BoxStyle.Tag,
                    Diamonds.GetValueOrDefault(extra.Tag, Colors.Gray), tagScale, Whole(extra.Part, rect.Width)));
            }
        }
        return boxes;
    }

    private const int CanvasHalfWidth = 520, CanvasHeight = 400;   // 12 slots reach about 430 either side

    /// <summary>
    /// The fixed strip along the bottom of the game that holds the hotbar's boxes and the tags above it. Only as
    /// wide as the hotbar needs: every redraw costs by its size. It stays put while boxes come and go, and is the
    /// game's whole width when asked for or when something would not fit (line-up outlines moved far off).
    /// </summary>
    public static Int32Rect HotbarCanvas(Int32Rect area, double scale, IReadOnlyList<SlotBox> boxes, bool wide = false)
    {
        var size = Math.Max(1, scale);
        var height = Math.Min(area.Height, (int)(CanvasHeight * size));
        var half = (int)(CanvasHalfWidth * size);
        var left = area.X + area.Width / 2 - half;
        var whole = wide || 2 * half >= area.Width || boxes.Any(b => b.Rect.X < left || b.Rect.X + b.Rect.Width > left + 2 * half);
        return new Int32Rect(whole ? area.X : left, area.Y + area.Height - height, whole ? area.Width : 2 * half, height);
    }

    /// <summary>The same draining bars on the cards of an open inventory.</summary>
    public static List<SlotBox> BuildInventory(IEnumerable<(Int32Rect Rect, Move Move)> cards, CooldownTracker tracker,
        TimeSpan now, double scale, bool showSeconds = false, TimerView? view = null)
    {
        view ??= new TimerView();
        var boxes = new List<SlotBox>();
        foreach (var (rect, move) in cards)
            if (view.Wants(move.Name) && tracker.SlotStatus(move, now) is { } timer && Wanted(timer, view))
                boxes.Add(TimerBox(rect, timer, scale * view.Size, showSeconds));
        return boxes;
    }

    private static bool Wanted(SlotTimer timer, TimerView view) =>
        timer.Kind is TimerKind.Snap or TimerKind.Running or TimerKind.WaitingForEnter or TimerKind.Orbs
            ? view.Snaps && !(view.OneSnap && timer.Shared)
            : view.Cooldowns;

    private static SlotBox TimerBox(Int32Rect slot, SlotTimer timer, double scale, bool showSeconds)
    {
        var box = SlotBoxFor(slot, timer) with { Scale = scale };
        if (showSeconds && timer.Note is null) box = box with { Label = Seconds(timer.Left) };
        if (timer.Guess) box = box with { Label = box.Label + "?" };   // an assumed length
        return box;
    }

    private const int MovementWidth = 96;

    /// <summary>Where the row of movement tags goes when not moved: the middle, about where it sat above the health bar.</summary>
    public const double UsualRowX = 50, UsualRowY = 75;

    /// <summary>The height tags stack up from: just above the slot, or above the health bar where that is in the way.</summary>
    private static int TagBase(Int32Rect[] slots, Int32Rect slot, int left, int width, double scale)
    {
        var shown = slots.Where(s => s.Width > 0).ToList();
        var middle = (shown.Min(s => s.X) + shown.Max(s => s.X + s.Width)) / 2;   // the hotbar is centred
        var overHealth = left < middle + HealthHalfWidth * scale && left + width > middle - HealthHalfWidth * scale;
        // Measured from the row, not the slot, so a selected slot's tags don't sit differently.
        var row = shown.Max(s => s.Y);
        return overHealth ? row - (int)Math.Round(HealthClearance * scale) : slot.Y - (int)Math.Round(Clearance * scale);
    }

    private static readonly Dictionary<MovementAction, (string Name, Color Color)> Movements = new()
    {
        [MovementAction.Dash] = ("Dash", Color.FromRgb(47, 120, 196)),
        [MovementAction.PerfectBlock] = ("PB", Color.FromRgb(227, 181, 30)),
        [MovementAction.Fist] = ("Fist", Color.FromRgb(160, 40, 35)),
        [MovementAction.DoubleJump] = ("Jump", Color.FromRgb(60, 130, 60)),
    };

    /// <summary>
    /// The row of tags you place yourself: the one snap cooldown, if wanted there, and whatever movement is cooling
    /// down, centred on a point given in percent of the game window and kept inside it. It has its own window, whose
    /// canvas (the game's width, one row high) only moves when you move the row.
    /// </summary>
    public static (List<SlotBox> Boxes, Int32Rect Canvas) TagRow(Int32Rect[] slots, Profile profile, CooldownTracker tracker,
        TimeSpan now, bool showSeconds, TimerView view, Int32Rect area, double xPercent, double yPercent)
    {
        var tags = new List<(string Name, Color Color, BoxStyle Style, TimeSpan Left, double Part)>();
        if (view is { Snaps: true, OneSnap: true } && tracker.SharedSnap(now) is { } snap)
            tags.Add((snap.Guess ? "Snap?" : "Snap", Diamonds["snap"], BoxStyle.SnapTag, snap.Left, snap.Part));
        foreach (var (action, remaining) in tracker.MovementTimers(now))
        {
            var (name, color) = Movements[action];
            tags.Add((name, color, BoxStyle.Tag, remaining, tracker.MovementPart(action, now)));
        }
        foreach (var tag in tracker.ClassTags(profile, now))
            tags.Add((tag.Name, Diamonds[tag.Kind == "mana" ? "snap" : "ice"], BoxStyle.Tag, tag.Left, tag.Part));

        var scale = ScaleOf(slots) * view.Size;
        int Px(int usual) => (int)Math.Round(usual * scale);
        var height = Px(TagHeight);
        var top = area.Y + (int)Math.Round(area.Height * Math.Clamp(yPercent, 0, 100) / 100) - height / 2;
        top = Math.Clamp(top, area.Y, Math.Max(area.Y, area.Y + area.Height - height));
        var canvas = new Int32Rect(area.X, top, area.Width, height);
        var boxes = new List<SlotBox>();
        if (tags.Count == 0) return (boxes, canvas);

        var width = tags.Count * Px(MovementWidth + TagGap) - Px(TagGap);
        var left = area.X + (int)Math.Round(area.Width * Math.Clamp(xPercent, 0, 100) / 100) - width / 2;
        left = Math.Clamp(left, area.X, Math.Max(area.X, area.X + area.Width - width));
        foreach (var (name, color, style, remaining, part) in tags)
        {
            boxes.Add(new SlotBox(new Int32Rect(left, top, Px(MovementWidth), height),
                showSeconds && remaining > TimeSpan.Zero ? $"{name} {Seconds(remaining)}" : name, style, color, scale, Whole(part, Px(MovementWidth))));
            left += Px(MovementWidth + TagGap);
        }
        return (boxes, canvas);
    }

    /// <summary>The size of the game's interface relative to usual, from the width of an ordinary slot.</summary>
    public static double ScaleOf(Int32Rect[] slots)
    {
        var widths = slots.Where(s => s.Width > 0).Select(s => s.Width).Order().ToList();
        if (widths.Count == 0) return 1;
        var scale = widths[(widths.Count - 1) / 2] / (double)SlotLocator.UsualWidth;
        return Math.Abs(scale - 1) < 0.14 ? 1 : scale;   // wobble, or a lone selected slot, not a different size
    }

    private static SlotBox SlotBoxFor(Int32Rect slot, SlotTimer timer)
    {
        var (style, color) = timer.Kind switch
        {
            TimerKind.Cooldown => (BoxStyle.Slot, Red),
            TimerKind.Starting => (BoxStyle.Slot, Grey),
            TimerKind.Active => (BoxStyle.Slot, Green),
            TimerKind.M2 => (BoxStyle.Slot, Amber),
            _ => (BoxStyle.Snap, SnapBlue),   // everything to do with snap casting
        };
        return new SlotBox(slot, timer.Note ?? "", style, color, Part: Whole(timer.Part, slot.Height));
    }

    private static string Seconds(TimeSpan left) => left.TotalSeconds < 10
        ? left.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)
        : Math.Ceiling(left.TotalSeconds).ToString(CultureInfo.InvariantCulture);

    /// <summary>Rounded to whole pixels of the bar, so the overlay is only redrawn when something visibly moves.</summary>
    private static double Whole(double part, int pixels) => Math.Ceiling(part * pixels) / pixels;
}
