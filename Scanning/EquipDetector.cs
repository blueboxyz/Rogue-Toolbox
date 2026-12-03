namespace RogueToolbox;

/// <summary>What the screen says about the equipped slot. Slot is null when nothing is equipped.</summary>
public readonly record struct Equip(bool Known, int? Slot)
{
    public static readonly Equip Unknown = new(false, null);
}

/// <summary>
/// The equipped slot is drawn a little larger than the others. Whenever that can't be judged for certain
/// the answer is "unknown", and the key presses are trusted instead.
/// </summary>
public class EquipDetector
{
    private const int UsualHeight = 53;
    private int _width, _height;   // the size of a slot that is not selected
    private bool _hasSeenOne;      // "none is larger" only means something once a larger one has been seen
    private Equip _last = Equip.Unknown;

    /// <summary>The size of a slot that is not selected: as measured, or the standard one until then.</summary>
    public (int Width, int Height) Usual => _width > 0 ? (_width, _height) : (SlotLocator.UsualWidth, UsualHeight);

    /// <summary>Judges one look at the hotbar. Two looks in a row must agree, which skips the growing animation.</summary>
    public Equip Observe(Located located)
    {
        var now = Judge(located);
        var agreed = now == _last ? now : Equip.Unknown;
        _last = now;
        return agreed;
    }

    private Equip Judge(Located located)
    {
        if (!located.Complete) return Equip.Unknown;
        var measured = located.Slots.Where(s => s.Measured).ToList();
        int width, height;

        // With three or more, the middle size is that of an ordinary slot. With fewer, use the last known.
        if (measured.Count >= 3)
        {
            _width = measured.Select(s => s.Rect.Width).Order().ElementAt((measured.Count - 1) / 2);
            _height = measured.Select(s => s.Rect.Height).Order().ElementAt((measured.Count - 1) / 2);
        }
        // With only one or two slots ever seen, assume the usual size if they are anywhere near it.
        if (_width == 0)
        {
            if (measured.Count == 0 || measured.Min(s => s.Rect.Width) is < 51 or > 66) return Equip.Unknown;
            (width, height) = (SlotLocator.UsualWidth, UsualHeight);
        }
        else (width, height) = (_width, _height);

        var margin = Math.Max(2, (int)Math.Round(width * 0.035));
        var larger = measured.Where(s => s.Rect.Width >= width + margin && s.Rect.Height >= height + margin).ToList();
        if (larger.Count == 1)
        {
            _hasSeenOne = true;
            return new Equip(true, larger[0].Slot);
        }

        // A slot that couldn't be measured might be the selected one.
        var certainlyNone = larger.Count == 0 && _hasSeenOne && measured.Count == located.Slots.Count;
        return certainlyNone ? new Equip(true, null) : Equip.Unknown;
    }
}
