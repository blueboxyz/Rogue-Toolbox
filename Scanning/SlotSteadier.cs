using System.Windows;

namespace RogueToolbox;

/// <summary>
/// The tab of a selected, bobbing slot is now and then read as another number. A slot that stays where it
/// was keeps its number until a different one has been read there several times running.
/// </summary>
public class SlotSteadier
{
    private const int Needed = 6;   // looks in a row, about a tenth of a second

    private List<LocatedSlot> _previous = [];
    private readonly Dictionary<int, (int Slot, int Times)> _doubted = [];   // by the number it had

    public Located Steady(Located located)
    {
        if (located.Slots.Count == 0) return located;

        var slots = new List<LocatedSlot>();
        foreach (var slot in located.Slots)
        {
            var before = _previous.FirstOrDefault(p => SamePlace(p.Rect, slot.Rect));
            if (before is null || before.Slot == slot.Slot)
            {
                if (before is not null) _doubted.Remove(before.Slot);
                slots.Add(slot);
                continue;
            }

            var seen = _doubted.TryGetValue(before.Slot, out var doubt) && doubt.Slot == slot.Slot ? doubt.Times + 1 : 1;
            _doubted[before.Slot] = (slot.Slot, seen);
            // Keeping the old number must not give two slots the same one.
            var keep = seen < Needed && located.Slots.All(other => ReferenceEquals(other, slot) || other.Slot != before.Slot);
            if (!keep) _doubted.Remove(before.Slot);
            slots.Add(keep ? slot with { Slot = before.Slot } : slot);
        }
        _previous = slots;
        return located with { Slots = slots.OrderBy(s => s.Slot).ToList() };
    }

    public void Forget()
    {
        _previous = [];
        _doubted.Clear();
    }

    // The same square, allowing for it growing and bobbing when selected.
    private static bool SamePlace(Int32Rect a, Int32Rect b) =>
        Math.Abs(a.X + a.Width / 2 - (b.X + b.Width / 2)) <= a.Width / 4 &&
        Math.Abs(a.Y + a.Height / 2 - (b.Y + b.Height / 2)) <= a.Height / 4;
}
