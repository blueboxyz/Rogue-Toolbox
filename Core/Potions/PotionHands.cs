namespace RogueToolbox;

/// <summary>
/// Takes an ingredient in hand, from the hotbar or else the inventory. The game only takes one ingredient per
/// taking out, so one that is still in hand is put away and taken out again. The last one is put away before
/// stirring.
/// </summary>
public class PotionHands(IPotionPack pack, Func<int, CancellationToken, Task> delay, bool leavesHand = false)
{
    private const int ReadPatienceMs = 1500, SlotPatienceMs = 500, CardPatienceMs = 2500, EquipPatienceMs = 800, QuickSlotMs = 30;
    // As short as a game running 60 pictures a second can be expected to follow.
    private const int PutAwayMs = 40, TakeOutMs = 50, PollMs = 10;
    private const string NotInFront = "the game is not in front";

    private string? _held;   // what was last taken out, for when the screen can't tell
    private int? _slot;      // its hotbar slot; null when it came from the inventory
    private readonly HashSet<string> _inInventory = [];   // found there before: not waited for on the hotbar

    /// <returns>Null when it is in hand, otherwise why not.</returns>
    public async Task<string?> TakeAsync(string ingredient, CancellationToken stop)
    {
        // Ore on an anvil leaves the hand by itself: pressing its slot again would take it out once more.
        if (leavesHand) _held = null;
        if (!await WaitAsync(() => pack.Ready, ReadPatienceMs, stop))
            return "the game is not in front, or its hotbar is not showing";
        int? slot = null;
        await WaitAsync(() => (slot = OnHotbar(ingredient)) is not null,
            _inInventory.Contains(ingredient) ? QuickSlotMs : SlotPatienceMs, stop);
        if (slot is null) _inInventory.Add(ingredient);
        var why = slot is { } at ? await FromHotbarAsync(ingredient, at, stop) : await FromInventoryAsync(ingredient, stop);
        _held = why is null ? ingredient : null;
        _slot = slot;
        return why;
    }

    /// <returns>Null when the hands are empty, otherwise why not.</returns>
    public async Task<string?> PutAwayAsync(CancellationToken stop)
    {
        if (leavesHand) { _held = null; return await SwitchAwayAsync(stop); }
        if (_held is not { } ingredient) return null;
        if (!await WaitAsync(() => pack.Ready, ReadPatienceMs, stop))
            return "the game is not in front, or its hotbar is not showing";
        var why = _slot is { } slot ? await ToHotbarAsync(ingredient, slot, stop) : await ToInventoryAsync(ingredient, stop);
        if (why is null) _held = null;
        return why;
    }

    /// <summary>
    /// For ore, which leaves the hand by itself: the game still wants the hands cleared before the hammer, which
    /// equipping and putting away any other item does. Nothing is pressed when there is no other item.
    /// </summary>
    private async Task<string?> SwitchAwayAsync(CancellationToken stop)
    {
        if (!await WaitAsync(() => pack.Ready, ReadPatienceMs, stop))
            return "the game is not in front, or its hotbar is not showing";
        var other = pack.Hotbar.Where(t => t.Key != _slot && !string.IsNullOrWhiteSpace(t.Value)).Select(t => (int?)t.Key).Min();
        if (other is not { } slot) return null;

        if (!await PressAsync(slot, TakeOutMs, stop)) return NotInFront;
        await WaitAsync(() => pack.InHand is not { Known: true } now || now.Slot == slot, EquipPatienceMs, stop);
        if (!await PressAsync(slot, PutAwayMs, stop)) return NotInFront;
        return await WaitAsync(() => pack.InHand is not { Known: true } now || now.Slot != slot, EquipPatienceMs, stop)
            ? null : "the hands could not be cleared";
    }

    private async Task<string?> ToHotbarAsync(string ingredient, int slot, CancellationToken stop)
    {
        // The last of a stack leaves the hand by itself: pressing then would do nothing, or take something out.
        if (pack.InHand is { Known: true } now && now.Slot != slot) return null;
        bool Away() => pack.InHand is not { Known: true } after || after.Slot != slot;

        if (!await PressAsync(slot, PutAwayMs, stop)) return NotInFront;
        if (await WaitAsync(Away, EquipPatienceMs, stop)) return null;
        if (!await PressAsync(slot, PutAwayMs, stop)) return NotInFront;
        return await WaitAsync(Away, EquipPatienceMs, stop) ? null : $"{ingredient} could not be put away";
    }

    private async Task<string?> ToInventoryAsync(string ingredient, CancellationToken stop)
    {
        if (!await pack.OpenInventoryAsync()) return $"the inventory did not open to put {ingredient} away";
        // No card means it was the last one, and the hand is empty already.
        (string Name, bool Selected)? card = null;
        await WaitAsync(() => (card = Card(ingredient)) is not null, SlotPatienceMs, stop);
        stop.ThrowIfCancellationRequested();
        var clicked = card is not { } found || await pack.ClickCardAsync(found.Name);
        if (clicked) await delay(PutAwayMs, stop);
        return await pack.CloseInventoryAsync() && clicked ? null : $"{ingredient} could not be put away";
    }

    private int? OnHotbar(string ingredient)
    {
        var read = pack.Hotbar.OrderBy(t => t.Key).ToList();
        return IngredientName.Find(ingredient, [.. read.Select(t => t.Value)]) is { } i ? read[i].Key : null;
    }

    private async Task<string?> FromHotbarAsync(string ingredient, int slot, CancellationToken stop)
    {
        bool Held() => pack.InHand is { Known: true } now ? now.Slot == slot : _held == ingredient;
        bool Taken() => pack.InHand is not { Known: true } now || now.Slot == slot;

        if (Held() && !await PressAsync(slot, PutAwayMs, stop)) return NotInFront;
        if (!await PressAsync(slot, TakeOutMs, stop)) return NotInFront;
        // When the screen can tell, make sure: a press too many or too few would leave the hand empty.
        if (await WaitAsync(Taken, EquipPatienceMs, stop)) return null;
        if (!await PressAsync(slot, TakeOutMs, stop)) return NotInFront;
        return await WaitAsync(Taken, EquipPatienceMs, stop) ? null : $"{ingredient} could not be taken in hand";
    }

    private async Task<bool> PressAsync(int slot, int thenMs, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if (!await pack.PressSlotAsync(slot, stop)) return false;
        await delay(thenMs, stop);
        return true;
    }

    private async Task<string?> FromInventoryAsync(string ingredient, CancellationToken stop)
    {
        if (!await pack.OpenInventoryAsync()) return $"no {ingredient} on the hotbar, and the inventory did not open";
        (string Name, bool Selected)? card = null;
        await WaitAsync(() => (card = Card(ingredient)) is not null, CardPatienceMs, stop);
        stop.ThrowIfCancellationRequested();
        if (card is not { } found)
        {
            await pack.CloseInventoryAsync();
            return $"no {ingredient} left on the hotbar or in the inventory";
        }
        var failed = $"{ingredient} in the inventory could not be clicked";
        // Clicking a card in hand puts it away, and clicking it again takes it out.
        if (found.Selected || _held == ingredient)
        {
            if (!await pack.ClickCardAsync(found.Name)) return failed;
            await delay(PutAwayMs, stop);
        }
        if (!await pack.ClickCardAsync(found.Name) || !await pack.CloseInventoryAsync()) return failed;
        await delay(TakeOutMs, stop);
        return null;
    }

    private (string Name, bool Selected)? Card(string ingredient)
    {
        var cards = pack.Cards;
        return IngredientName.Find(ingredient, [.. cards.Select(c => c.Name)]) is { } i ? cards[i] : null;
    }

    private async Task<bool> WaitAsync(Func<bool> until, int patience, CancellationToken stop)
    {
        for (var waited = 0; !until(); waited += PollMs)
        {
            if (waited >= patience) return false;
            await delay(PollMs, stop);
        }
        return true;
    }
}
