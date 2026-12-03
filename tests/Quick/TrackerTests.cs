using System.Windows;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>The cooldown rules, with made-up times.</summary>
static class TrackerTests
{
    public static void Run()
    {
    var db = Database();
    var t = new CooldownTracker(db);
    TimeSpan S(double s) => TimeSpan.FromSeconds(s);
    Profile Make(params string[] n)
    {
        var p = new Profile { Moves = n.Select(x => new Move { Name = x }).ToList() };
        for (var i = 0; i < n.Length; i++) p.Slots[i] = p.Moves[i].Id;
        return p;
    }
    void Click(Profile p, int slot, double at, bool right = false)
    {
        t.Unequip(); t.PressSlot(slot);
        if (right) t.RightClick(p, S(at)); else t.LeftClick(p, S(at));
    }
    (TimerKind? Kind, double Left) Slot(Profile p, int slot, double at)
    {
        var s = t.SlotStatus(p.MoveInSlot(slot)!, S(at));
        return (s?.Kind, s is null ? 0 : Math.Round(s.Left.TotalSeconds, 3));
    }
    double Row(Profile p, int slot, string tag, double at) =>
        t.RowTimers(p.MoveInSlot(slot)!, S(at)).Where(r => r.Tag == tag).Sum(r => Math.Round(r.Left.TotalSeconds, 3));
    // Snaps: Gate 6.5s, Celeritas 5s, Ignis with the user's own 15s
    // Potions: two seconds of drinking, which putting it away cancels
    var drinks = Make("Health Potion", "Feather Feet", "Demon Flip");
    t.Reset();
    Click(drinks, 0, 0);
    Check(Slot(drinks, 0, 1) == (TimerKind.Starting, 1) && Slot(drinks, 0, 3) == (TimerKind.Cooldown, 5), "potion: 2s drinking, then 6s cooldown");
    t.Reset();
    Click(drinks, 0, 0); t.PressSlot(0, S(1.5));
    Check(Slot(drinks, 0, 1.5).Kind is null && Slot(drinks, 1, 1.5).Kind is null, "unequipped while drinking: no cooldown for any potion");
    t.Reset();
    Click(drinks, 0, 0); t.PressSlot(2, S(1.9));
    Check(Slot(drinks, 0, 1.9).Kind is null, "switched to another slot while drinking: cancelled");
    t.Reset();
    Click(drinks, 0, 0); t.PressSlot(0, S(2.5));
    Check(Slot(drinks, 0, 2.5) == (TimerKind.Cooldown, 5.5), "put away after drinking: cooldown stays");
    t.Reset();
    t.Unequip(); t.EquipItem(drinks.Moves[0].Id, S(0)); t.LeftClick(drinks, S(0)); t.EquipItem(drinks.Moves[0].Id, S(1));
    Check(Slot(drinks, 0, 1).Kind is null, "card clicked again while drinking: cancelled");

    // Demon Flip's right click is tracked even with the optional M2 timers off
    t.Reset();
    var withM2 = t.TrackM2;
    t.TrackM2 = false; Click(drinks, 2, 0, right: true);
    Check(Slot(drinks, 2, 1) == (TimerKind.Cooldown, 7), "Demon Flip M2 with M2 timers off: still 8s on both clicks");
    t.TrackM2 = withM2;

    // Which timers are drawn
    {
        var shown = Make("Ignis", "Pommel Strike");
        shown.Moves[0].Cooldown2 = 10;
        t.Reset();
        Click(shown, 1, 0); Click(shown, 0, 0, right: true);
        var rects = new System.Windows.Int32Rect[12];
        rects[0] = new(100, 500, 54, 53); rects[1] = new(172, 500, 54, 53);
        var names = new string[12].Select(_ => "").ToArray();
        string Styles(TimerView view) => string.Join(",", OverlayBoxes.Build(rects, names, shown, t, S(1), false, false, view).Select(b => b.Style));
        Check(Styles(new TimerView()) == "Snap,Slot", "both kinds drawn: " + Styles(new TimerView()));
        Check(Styles(new TimerView(Cooldowns: false)) == "Snap", "cooldown timers off: " + Styles(new TimerView(Cooldowns: false)));
        Check(Styles(new TimerView(Snaps: false)) == "Slot", "snap timers off: " + Styles(new TimerView(Snaps: false)));
        shown.Moves.Add(new Move { Name = "Gate" });
        shown.Slots[2] = shown.Moves[2].Id;
        rects[2] = new(244, 500, 54, 53);
        var one = OverlayBoxes.Build(rects, names, shown, t, S(1), false, true, new TimerView(OneSnap: true));
        var tags = one.Where(b => b.Style == BoxStyle.SnapTag).ToList();
        Check(tags.Count == 1 && tags[0].Label == "Snap 9.0" && tags[0].Rect.Y < 400 && !one.Any(b => b.Style == BoxStyle.Snap),
            "one snap timer for two spells, above the hotbar: " + string.Join(" ", one.Select(b => $"{b.Style} {b.Label} {b.Rect}")));
        var each = OverlayBoxes.Build(rects, names, shown, t, S(1), false, false, new TimerView());
        Check(each.Count(b => b.Style == BoxStyle.Snap) == 2, "with it off, both spells are covered");
    }
    t.Reset();

    var spells = Make("Ignis", "Gate", "Celeritas", "Gelidus", "Snarvindur", "Viribus");
    spells.Moves[0].Cooldown2 = 15;
    Click(spells, 0, 0, right: true);
    Check(Slot(spells, 1, 0) == (TimerKind.Snap, 15) && Slot(spells, 2, 0) == (TimerKind.Snap, 15), "a 15s snap puts every snap on 15s");
    Click(spells, 2, 4, right: true);
    Check(Slot(spells, 2, 4) == (TimerKind.Snap, 11), "no other snap can be cast meanwhile");
    Click(spells, 2, 20, right: true);
    Check(Slot(spells, 0, 20) == (TimerKind.Snap, 5), "after a 5s snap, the 15s snap waits only 5s");
    t.Reset();
    Click(spells, 3, 0, right: true);
    Check(Slot(spells, 3, 8).Kind == TimerKind.Running && Slot(spells, 1, 8).Kind is null, "Gelidus runs without a cooldown yet");
    Click(spells, 1, 9, right: true);
    Check(Slot(spells, 1, 9).Kind is null, "no snap while Gelidus runs");
    t.LeftClick(spells, S(10));
    Check(Slot(spells, 1, 10) == (TimerKind.Snap, 3), "left click ends Gelidus and starts the 3s shared cooldown");
    t.Reset();
    Click(spells, 4, 0);
    Check(Slot(spells, 1, 0) == (TimerKind.Snap, 4.5), "left click Snarvindur locks snaps 4.5s");
    t.Reset();
    Click(spells, 5, 0);
    Click(spells, 1, 0, right: true); t.Confirm(S(0));
    Check(Slot(spells, 5, 0) == (TimerKind.Cooldown, 3) && Row(spells, 5, "snap", 0) == 6.5, "spell shows own cooldown plus snap row");

    var dark = Make("Tenebris", "Gate", "Ignis", "Viribus", "Sagitta Sol");
    dark.Moves[0].Cooldown2 = 20;
    t.Reset();
    Click(dark, 0, 0, right: true); foreach (var at in new[] { 2.0, 2, 2, 2 }) t.RightClick(dark, S(at));
    Check(Slot(dark, 0, 2) == (TimerKind.Snap, 20) && Slot(dark, 1, 0).Kind is null, "Tenebris snap leaves other snaps free");
    Click(dark, 2, 3, right: true);
    Check(Slot(dark, 1, 3) == (TimerKind.Snap, 10) && Slot(dark, 0, 3) == (TimerKind.Snap, 19), "Ignis 10s locks others, not Tenebris");
    Click(dark, 0, 25, right: true); foreach (var at in new[] { 27.0, 27, 27, 27 }) t.RightClick(dark, S(at));
    Check(Slot(dark, 0, 27) == (TimerKind.Snap, 20) && Slot(dark, 1, 27).Kind is null, "Tenebris recasts on its own");
    t.Reset(); Click(dark, 3, 0, right: true);
    Check(Slot(dark, 1, 0) == (TimerKind.Snap, 3), "snap Viribus 3s");
    t.Reset(); Click(dark, 4, 0, right: true);
    Check(Slot(dark, 1, 0) == (TimerKind.Snap, 3), "snap Sagitta Sol 3s");

    t.Reset(); db.Khei = true;
    Click(spells, 3, 0, right: true);
    t.LeftClick(spells, S(1));
    Check(Slot(spells, 3, 2).Kind == TimerKind.Running, "Khei: left click doesn't end Gelidus");
    t.RightRelease(S(4));
    Check(Slot(spells, 1, 4) == (TimerKind.Snap, 3), "Khei: letting go starts the 3s cooldown");
    db.Khei = false; t.Reset();
    Click(spells, 3, 0, right: true);
    t.RightRelease(S(1));
    Check(Slot(spells, 3, 2).Kind == TimerKind.Running, "Gaia: letting go doesn't end Gelidus");
    t.Reset();

    var cast = Make("Ignis", "Viribus", "Pommel Strike", "Gate");
    db.Khei = true; t.Reset(); Click(cast, 0, 0);
    Check(Slot(cast, 1, 0).Kind is null, "archived: Khei normal cast starts no shared cooldown");
    RogueLineage.KheiSpellCastCooldownEnabled = true;   // keep the archived rule tested
    db.Khei = true; t.Reset();
    Click(cast, 0, 0);
    Check(Slot(cast, 0, 0) == (TimerKind.Cooldown, 2) && Slot(cast, 1, 0) == (TimerKind.Cooldown, 2) && Slot(cast, 3, 0) == (TimerKind.Cooldown, 2), "Khei: a normal cast puts every spell on 2s");
    Check(Slot(cast, 2, 0).Kind is null, "Khei: non-spells are unaffected");
    Click(cast, 1, 1);
    Check(Slot(cast, 1, 1) == (TimerKind.Cooldown, 1), "Khei: casting during the shared cooldown does nothing");
    Click(cast, 1, 3);
    Check(Slot(cast, 1, 3) == (TimerKind.Cooldown, 3) && Slot(cast, 0, 3) == (TimerKind.Cooldown, 2), "Khei: own longer cooldown stays on its spell");
    t.Reset(); Click(cast, 0, 0, right: true);
    Check(Slot(cast, 1, 0) == (TimerKind.Snap, 10), "Khei: snap casting doesn't start the cast cooldown");
    db.Khei = false; t.Reset(); Click(cast, 0, 0);
    Check(Slot(cast, 1, 0).Kind is null, "Gaia: no shared cast cooldown");
    t.Reset();

    // Gate, stances, Tenebris, Power Surge, grace
    var sp = Make("Gate", "Ignis", "Rift Dive", "Withstand", "Blade Crash", "Tenebris", "Power Surge", "Axe", "Axe Kick");
    t.Reset(); Click(sp, 0, 0, right: true);
    Check(Slot(sp, 0, 1).Kind == TimerKind.WaitingForEnter && Slot(sp, 1, 1).Kind is null, "Gate waits for Enter");
    t.Confirm(S(2));
    Check(Slot(sp, 1, 2) == (TimerKind.Snap, 6.5), "Enter starts the 6.5s");
    t.Reset(); Click(sp, 0, 0, right: true);
    Check(Slot(sp, 1, 6) == (TimerKind.Snap, 5.5), "no Enter: starts after 5s");
    t.Reset(); Click(sp, 2, 0);
    t.LeftClick(sp, S(0.5));
    Check(Slot(sp, 2, 0.5).Kind == TimerKind.Active, "Rift Dive: no exit in the first second");
    t.LeftClick(sp, S(2));
    Check(Slot(sp, 2, 2) == (TimerKind.Cooldown, 27), "Rift Dive: exit starts 1s + 26s");
    t.Reset(); Click(sp, 4, 0);
    Check(Slot(sp, 4, 10) == (TimerKind.Cooldown, 14.5), "Blade Crash ends itself at 3.5s, then 1s + 20s");
    t.Reset(); Click(sp, 3, 0); t.LeftClick(sp, S(1));
    Check(Slot(sp, 3, 1) == (TimerKind.Cooldown, 6), "Withstand ended early: 6s at once");
    t.Reset(); sp.Moves[5].Cooldown2 = 20;
    Click(sp, 5, 0, right: true); t.RightClick(sp, S(1));
    Check(Slot(sp, 5, 1) is (TimerKind.Orbs, 0), "Tenebris: click before the orbs appear is ignored");
    foreach (var at in new[] { 3.0, 4, 5 }) t.RightClick(sp, S(at));
    Check(t.SlotStatus(sp.MoveInSlot(5)!, S(5))?.Note == "3/4", "Tenebris: three orbs sent");
    t.RightClick(sp, S(6));
    Check(Slot(sp, 5, 6) == (TimerKind.Snap, 20), "Tenebris: fourth orb starts the cooldown");
    t.Reset(); Click(sp, 7, 0, right: true); Click(sp, 6, 1);
    Check(Slot(sp, 7, 1).Kind is null, "Power Surge clears the axe M2");
    Click(sp, 7, 2, right: true);
    Check(Slot(sp, 7, 2).Kind is null, "axe M2 free during Power Surge");
    Click(sp, 7, 5, right: true);
    Check(Slot(sp, 7, 5) == (TimerKind.M2, 3), "axe M2 back to 3s afterwards");
    t.Reset(); Click(sp, 8, 0); Click(sp, 8, 8.8);
    Check(Slot(sp, 8, 8.8) == (TimerKind.Cooldown, 9), "a click 0.2s early counts");
    t.Reset();

    // Research fixes
    t.Reset(); db.Khei = false;
    var r = Make("Manus Dei", "Gate", "Thunder Spear Crash", "Elegant Slash", "Violent Slash", "Needle's Eye", "Threading Needle",
        "Health Potion", "Fire Protection", "Soul Rip", "Decompose", "Azure Ignition");
    r.Moves[0].Cooldown2 = 20;
    Click(r, 0, 0, right: true);
    Check(Slot(r, 0, 0) == (TimerKind.Snap, 20) && Slot(r, 1, 0).Kind is null, "snap Manus Dei cools only itself");
    Click(r, 2, 0); Check(Slot(r, 2, 0).Left == 13, "Thunder Spear Crash 13s in Gaia");
    t.Reset(); db.Khei = true; Click(r, 2, 0); Check(Slot(r, 2, 0).Left == 10, "and 10s in Khei"); db.Khei = false; t.Reset();
    Click(r, 4, 0); Check(Slot(r, 3, 0).Left == 10.5, "Violent Slash shares Elegant Slash's cooldown");
    Click(r, 6, 0); Check(Slot(r, 5, 0).Left == 11.5, "Threading Needle shares with Needle's Eye");
    Click(r, 7, 0); Check(Slot(r, 8, 2).Left == 6, "potions share 6s, after the drinking");
    Click(r, 9, 0, right: true);
    Check(Slot(r, 9, 10) == (TimerKind.Active, 15) && Slot(r, 9, 30).Left == 30, "Soul Rip: 25s buff then 35s");
    Click(r, 10, 0, right: true); Check(Slot(r, 10, 0).Kind is null, "Decompose M2 needs the state");
    Click(r, 10, 1); Check(t.SlotStatus(r.MoveInSlot(10)!, S(1))?.Note == "ON", "Decompose on");
    Click(r, 10, 2, right: true); Check(Slot(r, 10, 2) == (TimerKind.M2, 31), "Decompose M2 31s");
    Click(r, 10, 4); Check(Slot(r, 10, 40).Kind is null, "Decompose off again");
    var az = Make("Azure Ignition", "Puncture"); t.Reset();
    Click(az, 1, 0); Check(Slot(az, 1, 0).Left == 19, "Puncture 19s");
    t.Reset(); Click(az, 0, 0); Click(az, 1, 1); Check(Slot(az, 1, 1).Left == 16.5, "Azure Puncture 16.5s");
    Click(az, 1, 40); Check(Slot(az, 1, 40).Left == 19, "Azure ends after 30s");
    // Movement
    t.Reset(); t.Unequip();
    double Move_(MovementAction a, double at) => t.MovementTimers(S(at)).Where(x => x.Action == a).Sum(x => Math.Round(x.Left.TotalSeconds, 3));
    t.Reset(); t.Dash(S(0), backwards: true);
    Check(Move_(MovementAction.Dash, 0) == 2.5, "backwards dash is 2.5s");
    t.Reset();
    t.Dash(S(0)); t.PerfectBlock(S(0)); t.Fist(S(0));
    Check(Move_(MovementAction.Dash, 0) == 1.5 && Move_(MovementAction.PerfectBlock, 0) == 3 && Move_(MovementAction.Fist, 0) == 2.8, "dash, PB and fist");
    t.Reset(); t.PressSlot(0); t.Fist(S(0)); Check(Move_(MovementAction.Fist, 0) == 0, "no fist while something is equipped");
    r.Switches[Traits.Whisperer] = true;
    t.Jump(r, S(1)); t.Jump(r, S(1.2)); Check(Move_(MovementAction.DoubleJump, 1.2) == 4.1, "Whisperer double jump");
    t.Reset(); t.Jump(az, S(1)); t.Jump(az, S(1.2)); Check(Move_(MovementAction.DoubleJump, 1.2) == 0, "no double jump for others");
    t.Reset();

    foreach (var hz in new[] { 60, 75, 144, 240 })
    {
        var limiter = new FrameLimiter(60);
        var drawn = Enumerable.Range(0, hz * 10).Count(i => limiter.IsDue(TimeSpan.FromSeconds((double)i / hz)));
        Check(Math.Abs(drawn / 10.0 - Math.Min(hz, 60)) <= 1.5, $"frame limit on a {hz} Hz screen: {drawn / 10.0}/s");
    }

    {
        var off = new CooldownTracker(db) { TrackDodges = false, TrackM2 = false, TrackPerfectBlock = false };
        var o = Make("Sword", "Ignis");
        off.Dash(S(0)); off.PerfectBlock(S(0)); off.Fist(S(0));
        off.PressSlot(0); off.RightClick(o, S(0));
        Check(!off.MovementTimers(S(0)).Any() && off.SlotStatus(o.MoveInSlot(0)!, S(0)) is null, "optional timers off: no dodge or M2 timers");
        off.PressSlot(1); off.RightClick(o, S(1));
        Check(off.SlotStatus(o.MoveInSlot(1)!, S(1))?.Kind == TimerKind.Snap, "snap casts still tracked with M2 off");
        off.TrackDodges = true; off.Dash(S(2));
        off.TrackDodges = false; off.ClearDisabled();
        Check(!off.MovementTimers(S(2)).Any(), "switching off drops running dodge timers");
    }

    {
        var drain = new CooldownTracker(db);
        var q = Make("Pommel Strike", "Hyper Body", "Ignis", "Gate");
        drain.PressSlot(0); drain.LeftClick(q, S(0));
        Check(Math.Abs(drain.SlotStatus(q.MoveInSlot(0)!, S(7.75))!.Part - 0.5) < 0.01, "bar is half full half way through");
        drain.Unequip(); drain.PressSlot(1); drain.LeftClick(q, S(0));
        Check(Math.Abs(drain.SlotStatus(q.MoveInSlot(1)!, S(46.5))!.Part - 0.5) < 0.01 && Math.Abs(drain.SlotStatus(q.MoveInSlot(1)!, S(106.5))!.Part - 0.5) < 0.01,
            "effect and cooldown each drain from full");
        drain.Unequip(); drain.PressSlot(2); drain.RightClick(q, S(0));
        Check(Math.Abs(drain.SlotStatus(q.MoveInSlot(3)!, S(5))!.Part - 0.5) < 0.01, "shared snap bar follows the snap that was used");
    }

    {
        var split = new CooldownTracker(db) { TrackDodges = true, TrackPerfectBlock = false };
        split.Dash(S(0)); split.PerfectBlock(S(0));
        Check(split.MovementTimers(S(0)).Select(x => x.Action).SequenceEqual(new[] { MovementAction.Dash }), "PB off, dash still on");
        split.TrackDodges = false; split.TrackPerfectBlock = true; split.ClearDisabled(); split.Dash(S(1)); split.PerfectBlock(S(1));
        Check(split.MovementTimers(S(1)).Select(x => x.Action).SequenceEqual(new[] { MovementAction.PerfectBlock }), "dash off, PB on its own");
        var sec = Make("Pommel Strike"); split.PressSlot(0); split.LeftClick(sec, S(1));
        var slotRects = HotbarScanner.SlotRects(new BarLayout(), 1920, 1080);
        var keysList = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
        string SlotLabel(bool show) => OverlayBoxes.Build(slotRects, keysList, sec, split, S(2), false, show).First(b => b.Style == BoxStyle.Slot).Label;
        Check(SlotLabel(false) == "" && SlotLabel(true) == "15", "seconds only when switched on");
    }

    // M1 / M2
    var moves = Make("Sword", "Demon Flip", "Blade Flash", "Hyper Body", "Pommel Strike");
    t.Reset();
    Click(moves, 0, 0);
    Check(Slot(moves, 0, 0).Kind is null, "weapon left click has no cooldown");
    Click(moves, 0, 1, right: true);
    Check(Slot(moves, 0, 1) == (TimerKind.M2, 3), "weapon right click is 3s");
    Click(moves, 1, 0, right: true);
    Check(Slot(moves, 1, 0) == (TimerKind.Cooldown, 8), "shared M2 puts M1 on cooldown too");
    Click(moves, 2, 0);
    Check(Slot(moves, 2, 0) == (TimerKind.Cooldown, 10) && Row(moves, 2, "m2", 0) == 0, "split: M1 leaves M2 free");
    Click(moves, 2, 1, right: true);
    Check(Row(moves, 2, "m2", 1) == 21 && Slot(moves, 2, 1) == (TimerKind.Cooldown, 9), "split: M2 has its own timer");
    Click(moves, 3, 0);
    Check(Slot(moves, 3, 0.75) == (TimerKind.Starting, 0.75), "Hyper Body takes 1.5s to start");
    Check(Slot(moves, 3, 31.5) == (TimerKind.Active, 60), "then shows 90s active");
    Check(Slot(moves, 3, 101.5) == (TimerKind.Cooldown, 20), "then its 30s cooldown");
    var surge = Make("Action Surge");
    t.Reset(); Click(surge, 0, 0);
    Check(Slot(surge, 0, 1) == (TimerKind.Active, 1) && Slot(surge, 0, 4) == (TimerKind.Cooldown, 18), "Action Surge: 2s active, then 20s");
    Click(moves, 4, 0);
    Click(moves, 4, 5);
    Check(Slot(moves, 4, 5) == (TimerKind.Cooldown, 10.5), "Pommel 15.5s, second click doesn't restart");
    moves.Moves[4].Cooldown = 9; t.Reset(); Click(moves, 4, 0);
    Check(Slot(moves, 4, 0) == (TimerKind.Cooldown, 9), "user value overrides database");

    // Charges
    var solan = Make("Charged Blow", "Thunder Charge", "White Fire Charge", "Flame Charge", "Ice Charge");
    t.Reset();
    Click(solan, 0, 99);
    Check(!t.RowTimers(solan.MoveInSlot(0)!, S(99)).Any(), "no charge: Charged Blow does nothing");
    Click(solan, 1, 100); Click(solan, 0, 101);
    Check(t.ActiveCharge(S(101)) == "thunder" && Slot(solan, 0, 101) == (TimerKind.Cooldown, 13), "charge stays on after Charged Blow");
    Click(solan, 0, 114.5);
    Check(Row(solan, 0, "thunder", 114.5) == 13, "same charge can blow again once ready");
    t.Reset(); Click(solan, 1, 100); Click(solan, 0, 101);
    Click(solan, 2, 102); Click(solan, 0, 103);
    Click(solan, 3, 104); Click(solan, 0, 105);
    Click(solan, 4, 106); Click(solan, 0, 107);
    Check(Row(solan, 0, "thunder", 108) == 6 && Row(solan, 0, "white fire", 108) == 8 && Row(solan, 0, "flame", 108) == 10
          && Row(solan, 0, "ice", 108) == 16.7, "four separate charged blow cooldowns");
    Click(solan, 4, 113);
    Check(Slot(solan, 0, 113) == (TimerKind.Cooldown, 11.7) && t.ActiveCharge(S(113)) == "ice", "blocked charge shows on slot and is kept");
    Check(t.ActiveCharge(S(144)) is null, "charge expires after 30s");
    }
}
