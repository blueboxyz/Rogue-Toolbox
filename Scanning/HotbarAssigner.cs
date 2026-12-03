namespace RogueToolbox;

/// <summary>Updates a profile's slots from what was read on screen.</summary>
public static class HotbarAssigner
{
    /// <param name="texts">Text read per visible slot number.</param>
    /// <param name="clearMissing">True when it is certain that the slots not in <paramref name="texts"/> are gone.</param>
    /// <returns>True when the profile changed.</returns>
    public static bool Apply(Profile profile, IReadOnlyDictionary<int, string> texts, List<Move> candidates, bool clearMissing)
    {
        var before = (string?[])profile.Slots.Clone();
        var matches = texts.ToDictionary(t => t.Key, t => MoveMatcher.Match(t.Value, candidates));
        var seen = matches.Values.OfType<Move>().Select(m => m.Id).ToHashSet();

        for (var slot = 0; slot < Profile.SlotCount; slot++)
        {
            if (!matches.TryGetValue(slot, out var move))
            {
                if (clearMissing) profile.Slots[slot] = null;
            }
            else if (move is not null)
            {
                // Moves found in the database are added to the profile automatically.
                if (!profile.Moves.Contains(move)) profile.Moves.Add(move);
                profile.Slots[slot] = move.Id;
            }
            // Unreadable: keep what was there (it may have been picked by hand), unless that move is now elsewhere.
            else if (profile.Slots[slot] is { } old && seen.Contains(old)) profile.Slots[slot] = null;
        }
        return !before.SequenceEqual(profile.Slots);
    }
}
