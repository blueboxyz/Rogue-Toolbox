using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using static Support;

/// <summary>The race and class switches and rules, with made-up times and a drawn "Dodges:" text.</summary>
internal static class ClassTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    private static Profile Make(params string[] names)
    {
        var profile = new Profile { Moves = names.Select(n => new Move { Name = n }).ToList() };
        for (var i = 0; i < names.Length; i++) profile.Slots[i] = profile.Moves[i].Id;
        return profile;
    }

    public static void Run()
    {
        var db = Database();
        Switches(db);
        Moves(db);
        ManaDashes(db);
        FischeranDodges(db);
        Awakened(db);
        Reading();
    }

    private static void Switches(MoveDatabase db)
    {
        var profile = new Profile();
        Check(Traits.All.Select(t => t.Id).Distinct().Count() == Traits.All.Count, "every switch has its own id");
        Check(Traits.All.SelectMany(t => t.Moves).All(m => db.Find(m) is not null), "every switch's moves are in the database");
        Check(Traits.IsOn(profile, "haseldan") && !Traits.IsOn(profile, Traits.Fischeran) && !Traits.IsOn(profile, Traits.Whisperer),
            "move timers start on, the rest off");
        profile.Switches["haseldan"] = false;
        Check(!Traits.Shows(profile, "Bloodline") && Traits.Shows(profile, "Galvanize") && Traits.Shows(profile, "Pommel Strike"),
            "switching one off hides only its moves");
    }

    private static void Moves(MoveDatabase db)
    {
        var profile = Make("Bloodline", "Galvanize", "Flood", "Enshroud");
        var tracker = new CooldownTracker(db);
        SlotTimer? Use(int slot, double at, double look)
        {
            tracker.Unequip();
            tracker.PressSlot(slot, S(at));
            tracker.LeftClick(profile, S(at));
            return tracker.SlotStatus(profile.MoveInSlot(slot)!, S(look));
        }
        Check(Use(0, 0, 1) is { Kind: TimerKind.Active } && tracker.SlotStatus(profile.Moves[0], S(36)) is { Kind: TimerKind.Cooldown, Left.TotalSeconds: 5999 },
            "Bloodline: 30s and 5s of Red Veil, then 6000s");
        Check(Use(1, 0, 1) is { Kind: TimerKind.Starting } && tracker.SlotStatus(profile.Moves[1], S(10)) is { Kind: TimerKind.Active },
            "Galvanize: starts 1.8s after the click");
        Check(Use(2, 0, 44) is { Kind: TimerKind.Active }, "Flood: 30s and 15s of Flood Finite before the cooldown");

        profile.Switches[Traits.Whisperer] = true;
        tracker.Jump(profile, S(100));
        tracker.Jump(profile, S(100.2));
        double Jumping(double at) => tracker.MovementTimers(S(at)).Where(t => t.Action == MovementAction.DoubleJump).Sum(t => t.Left.TotalSeconds);
        Check(Math.Abs(Jumping(100.2) - 4.1) < 0.01, "Whisperer's double jump when switched on");
        Use(3, 200, 201);
        tracker.Jump(profile, S(202));
        tracker.Jump(profile, S(202.2));
        Check(Math.Abs(Jumping(202.2) - 2.1) < 0.01, "a shorter one while Enshroud lasts");
        profile.Switches[Traits.Whisperer] = false;
        tracker.ClearSwitchedOff(profile);
        Check(Jumping(202.3) == 0, "switching it off drops its timer");
    }

    private static void ManaDashes(MoveDatabase db)
    {
        var profile = new Profile();
        var tracker = new CooldownTracker(db) { TrackDodges = true };
        string Mana(double at) => tracker.ClassTags(profile, S(at)).FirstOrDefault(t => t.Kind == "mana")?.Name ?? "";
        bool Ordinary(double at) => tracker.MovementTimers(S(at)).Any(t => t.Action == MovementAction.Dash);

        tracker.Dash(profile, S(0), false, hasMana: true);
        Check(Mana(0) == "" && Ordinary(0), "without the switch, a dash is an ordinary one");
        tracker.Reset();
        profile.Switches[Traits.ManaDash] = true;
        tracker.Dash(profile, S(10), false, true);
        tracker.Dash(profile, S(10.1), false, true);
        Check(Mana(10.1) == "Dash 4/5" && !Ordinary(10.1), "with mana it takes one mana dash, and spamming takes no more");
        tracker.Dash(profile, S(11), false, false);
        Check(Mana(11) == "Dash 4/5" && Ordinary(11), "without mana it is an ordinary dash");
        tracker.Reset();
        tracker.ChargePressed(S(20));
        tracker.Dash(profile, S(20.1), false, false);
        Check(Mana(20.1) == "Dash 4/5" && Ordinary(20.1), "G and dash at once with no mana uses both");
        tracker.Reset();
        tracker.ChargePressed(S(30));
        tracker.Dash(profile, S(30.4), false, false);
        Check(Mana(30.4) == "Dash 4/5" && !Ordinary(30.4), "G just before is a mana dash");
        Check(Mana(36) == "Dash 5/5", "each comes back after 5.2s, and the tag stays while switched on");
        profile.Switches[Traits.ManaDash] = false;
        Check(Mana(37) == "", "no tag with it switched off");
    }

    // Any three clearly different pictures stand in for the numbers.
    private static bool[,] Digit(int n)
    {
        var picture = new bool[11, 20];
        for (var y = 0; y < 11; y++) picture[y, n] = picture[y, n + 5] = true;
        return picture;
    }

    private static void FischeranDodges(MoveDatabase db)
    {
        var profile = new Profile();
        profile.Switches[Traits.Fischeran] = true;
        var tracker = new CooldownTracker(db);
        void Look(bool? present, int digit, double at) => tracker.Dodges(profile, present, present == true ? Digit(digit) : null, S(at));
        string Tag(double at) => tracker.ClassTags(profile, S(at)).FirstOrDefault(t => t.Kind == "dodges")?.Name ?? "";

        Look(false, 0, 0);
        Check(Tag(0) == "", "no text, no counter");
        Look(true, 4, 1);
        Check(Tag(1) == "Dodges 4", "the text showing is the first dodge used");
        Look(true, 3, 2);
        Look(true, 3, 2.1);
        Check(Tag(2.1) == "Dodges 4", "a new number must stay a moment");
        Look(true, 3, 2.2);
        Check(Tag(2.2) == "Dodges 3", "a new number is one fewer");
        Look(false, 0, 3);
        Look(false, 0, 4.5);
        Check(Tag(4.5) == "", "text gone with dodges left: they are back");
        Look(true, 4, 10);
        Check(tracker.ClassTags(profile, S(40)).Single().Left == S(30), "60s to regenerate");
        Check(Tag(71) == "", "and then the counter is gone");
    }

    private static void Awakened(MoveDatabase db)
    {
        var profile = Make("Awakened");
        profile.Switches[Traits.DzinDodges] = true;
        var tracker = new CooldownTracker(db);
        tracker.PressSlot(0);
        tracker.LeftClick(profile, S(0));
        tracker.Dodges(profile, true, Digit(1), S(1));
        Check(tracker.ClassTags(profile, S(1)).Single().Name == "Dodges 10", "Awakened starts with 10 dodges");
        tracker.Dodges(profile, false, null, S(3));
        tracker.Dodges(profile, false, null, S(4.5));
        Check(tracker.SlotStatus(profile.Moves[0], S(5)) is { Kind: TimerKind.Cooldown } && !tracker.ClassTags(profile, S(5)).Any(),
            "the text gone ends Awakened and starts its cooldown");
        tracker.Reset();
        tracker.PressSlot(0);
        tracker.LeftClick(profile, S(10));
        tracker.LeftClick(profile, S(15));
        Check(tracker.SlotStatus(profile.Moves[0], S(16)) is { Kind: TimerKind.Cooldown, Left.TotalSeconds: 59 },
            "clicking Awakened again switches it off");
    }

    private static void Reading()
    {
        // The label and a block for the number, drawn white on dark.
        var label = DodgeTextReader.Label;
        var pixels = new byte[145 * 46 * 4];
        void White(int x, int y)
        {
            var i = (y * 145 + x) * 4;
            pixels[i] = pixels[i + 1] = pixels[i + 2] = pixels[i + 3] = 255;
        }
        for (var y = 0; y < label.Length; y++)
            for (var x = 0; x < label[0].Length; x++)
                if (label[y][x] == '#') White(x + 9, y + 12);
        for (var y = 14; y < 20; y++) White(9 + 70, y);

        BitmapSource Picture(byte[] bytes)
        {
            var picture = BitmapSource.Create(145, 46, 96, 96, PixelFormats.Bgra32, null, bytes, 145 * 4);
            picture.Freeze();
            return picture;
        }
        var (present, number) = DodgeTextReader.Read(Picture(pixels), 1);
        Check(present == true && number is not null && number.Cast<bool>().Count(b => b) == 6, "the label is found and the number cut out");
        Check(DodgeTextReader.Read(Picture(new byte[145 * 46 * 4]), 1).Present == false, "nothing there: no label");
        Check(DodgeTextReader.Read(Picture(Enumerable.Repeat((byte)255, 145 * 46 * 4).ToArray()), 1).Present is null,
            "a white screen can't be judged");
    }
}
