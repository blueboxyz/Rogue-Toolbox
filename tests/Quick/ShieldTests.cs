using RogueToolbox;
using static Support;

/// <summary>The mana shield after a snap. Nothing is really pressed.</summary>
static class ShieldTests
{
    public static async Task Run()
    {
        var db = Database();
        Check("snap Ignis and Snarvindur get a shield", ManaShield.After(db.Find("Ignis")) && ManaShield.After(db.Find("Snarvindur")));
        Check("other spells do not", !ManaShield.After(db.Find("Gelidus")) && !ManaShield.After(null));

        var tracker = new CooldownTracker(db);
        var move = new Move { Name = "Ignis" };
        var hotbar = new Profile { Moves = [move] };
        hotbar.Slots[0] = move.Id;
        tracker.PressSlot(0);
        var at = TimeSpan.FromSeconds(1);
        Check("a snap is ready to start", tracker.SnapReady(hotbar, at));
        tracker.RightClick(hotbar, at);
        Check("not while its cooldown runs", !tracker.SnapReady(hotbar, at + TimeSpan.FromSeconds(1)));
        Check("ready again afterwards", tracker.SnapReady(hotbar, at + TimeSpan.FromSeconds(60)));

        var saved = new ShieldSettings { DelayMs = 150, HoldMs = 500 };
        saved.Upgrade();
        Check("the old defaults become the new ones", (saved.DelayMs, saved.HoldMs) == (50, 215));
        saved = new ShieldSettings { DelayMs = 150, HoldMs = 300 };
        saved.Upgrade();
        Check("your own times are kept", (saved.DelayMs, saved.HoldMs) == (150, 300));

        var settings = new ShieldSettings { DelayMs = 20, HoldMs = 60 };
        var (mayRun, blocking) = (true, false);
        var keys = new List<string>();
        var shield = new ShieldPresser(settings, () => mayRun, () => blocking, (scan, down) =>
        {
            lock (keys) keys.Add($"{(scan == 0x22 ? "g" : "f")}{(down ? "+" : "-")}");
        });
        async Task<string> Raise()
        {
            keys.Clear();
            await shield.RaiseAsync();
            return string.Join(" ", keys);
        }
        var pressed = await Raise();
        Check("taps G, then holds F", pressed == "g+ g- f+ f-", pressed);
        settings.TapG = false;
        Check("without the G tap", await Raise() == "f+ f-");
        blocking = true;
        Check("holding F yourself: left alone", await Raise() == "");
        (blocking, mayRun) = (false, false);
        Check("game lost the keyboard: nothing", await Raise() == "");
    }
}
