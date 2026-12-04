using System.Runtime.InteropServices;
using System.Windows;
using RogueToolbox;
using static Support;

/// <summary>The macro runner against a pretend game: nothing is really pressed.</summary>
static class MacroTests
{
    public static async Task Run()
    {
Macro Fetch(params MacroStep[] steps) => new() { Name = "t", Steps = [.. steps] };
MacroStep S(MacroAction a, string v = "") => new() { Action = a, Value = v };
Macro Helmet() => Fetch(S(MacroAction.OpenInventory), S(MacroAction.LeftClickItem, "Sigil Helmet"), S(MacroAction.CloseInventory));

async Task<(Fake fake, string? outcome)> Run(Macro macro, Action<Fake>? arrange = null)
{
    var fake = new Fake();
    arrange?.Invoke(fake);
    var runner = new MacroRunner(fake, fake) { StepDelayMs = 5 };
    fake.Runner = runner;
    var outcome = await runner.RunAsync(macro);
    return (fake, outcome);
}

var (f, o) = await Run(Helmet());
Check("open, click the helmet, close, mouse back", f.Log == "key41 move125,225 left key41 move900,100", f.Log + " | " + o);
Check("says done", o == "t: done.", o ?? "null");
Check("your mouse is held for the item click, and let go after", f.HeldAtClick is [true] && !f.Held);

(f, o) = await Run(Helmet(), x => x.InventoryOpen = true);
Check("inventory already open: not toggled shut first", f.Log == "move125,225 left key41 move900,100", f.Log);

(f, o) = await Run(Helmet(), x => x.ShiftLock = true);
Check("shiftlock: off to click, back on", f.Log == "key41 move125,225 key42 move125,225 left key41 key42 move900,100", f.Log);
Check("shiftlock ends as it began", f.ShiftLock);

(f, o) = await Run(Fetch(S(MacroAction.RightClickItem, "sigil helmet"), S(MacroAction.PressSlot, "="), S(MacroAction.LeftClick)), x => x.InventoryOpen = true);
Check("right click item, slot key, world click where the mouse was", f.Log == "move125,225 right key13 move900,100 left move900,100", f.Log);

(f, o) = await Run(Fetch(S(MacroAction.OpenInventory), S(MacroAction.LeftClickItem, "Nothing")));
Check("missing item: stops without clicking", !f.Log.Contains("left") && o!.Contains("not in the inventory"), f.Log + " | " + o);

(f, o) = await Run(Helmet(), x => x.InventoryDead = true);
Check("inventory never opens: stops", f.Log == "key41" && o!.Contains("did not open"), f.Log + " | " + o);

(f, o) = await Run(Helmet(), x => x.CanRun = false);
Check("game not in front: nothing is sent", f.Log == "" && o is null, f.Log);

(f, o) = await Run(Helmet(), x => x.LoseFocusAfterKey = true);
Check("focus lost midway: nothing more is sent", f.Log == "key41" && o!.Contains("not in front"), f.Log + " | " + o);

(f, o) = await Run(Helmet(), x => x.StopAfterKey = true);
Check("Escape stops it", !f.Log.Contains("left") && o == "t stopped.", f.Log + " | " + o);
Check("and lets go of the mouse", !f.Held);
(f, o) = await Run(Fetch(S(MacroAction.LeftClick), S(MacroAction.PressSlot, "1")));
Check("nothing to aim at: the mouse is never held", f.HeldAtClick is [false] && !f.Held);

(f, o) = await Run(Helmet(), x => x.CardX = [100, 300]);
Check("card moved after the mouse got there: follows it, then clicks", f.Log == "key41 move125,225 move325,225 left key41 move900,100", f.Log + " | " + o);
(f, o) = await Run(Helmet(), x => x.UnreadUnderMouse = true);
Check("card lit up under the mouse and unread: still clicked", f.Log.Contains("move125,225 left") && o == "t: done.", f.Log + " | " + o);
(f, o) = await Run(Helmet(), x => x.GoneUnderMouse = true);
Check("card gone before the click: nothing clicked", !f.Log.Contains("left") && o!.Contains("out of sight"), f.Log + " | " + o);

int? Pick(string wanted, bool knownName, params (string, bool)[] cards) => ItemMatcher.Find(wanted, cards, knownName);
Check("item: exact name, spacing and case aside", Pick("ice charge", true, ("Fire Charge", true), ("Ice Charge", true)) == 1);
Check("item: another known move is not close enough", Pick("Ice Charge", true, ("Fire Charge", true), ("", false)) is null);
Check("item: an unknown item read a letter off", Pick("Sigil Helmet", false, ("Gate", true), ("Sigil Heimet", false)) == 1);
Check("item: a typing slip still finds a known one", Pick("Pommel Strik", false, ("Pommel Strike", true)) == 0);

(f, o) = await Run(Fetch(S(MacroAction.Wait, "soon")));
Check("bad step refused", f.Log == "" && o!.Contains("Step 1"), o ?? "null");

(f, o) = await Run(Fetch(S(MacroAction.ClickMenu)));
Check("menu: moves to the button and clicks it", f.Log == "move920,50 left move900,100" && o == "t: done.", f.Log + " | " + o);
(f, o) = await Run(Fetch(S(MacroAction.ClickMenu)), x => x.ShiftLock = true);
Check("menu with shiftlock", f.Log == "move920,50 key42 move920,50 left key42 move900,100", f.Log);
(f, o) = await Run(Fetch(S(MacroAction.ClickMenu)), x => x.NoMenu = true);
Check("no menu button: nothing clicked", f.Log == "" && o!.Contains("Menu button was not found"), f.Log + " | " + o);

var turn = Fetch(S(MacroAction.Turn180, "360"));
(f, o) = await Run(turn);
Check("turn: Shiftlock on, move, Shiftlock off, mouse back",
    f.Log == "move620,300 key42 move620,300 turn360 key42 move900,100" && !f.ShiftLock && o == "t: done.", f.Log + " | " + o);
Check("and the mouse is let go of after", !f.Held);
(f, o) = await Run(turn, x => x.ShiftLock = true);
Check("turn with Shiftlock already on: left on", f.Log == "move620,300 turn360 move900,100" && f.ShiftLock, f.Log + " | " + o);
(f, o) = await Run(turn, x => x.ShiftDead = true);
Check("turn without a working Shiftlock key: nothing turned",
    !f.Log.Contains("turn") && o!.Contains("did not switch on"), f.Log + " | " + o);
(f, o) = await Run(turn, x => x.StopAfterKey = true);
Check("turn stopped by Escape: Shiftlock put back", !f.Log.Contains("turn") && !f.ShiftLock && o == "t stopped.", f.Log + " | " + o);
(f, o) = await Run(turn, x => x.CanRun = false);
Check("turn outside the game: nothing sent", f.Log == "", f.Log);
Check("a turn needs a distance", Fetch(S(MacroAction.Turn180)).Problem() is not null && turn.Problem() is null);

// Pressing again while running does nothing.
var fake2 = new Fake();
var busy = new MacroRunner(fake2, fake2) { StepDelayMs = 5 };
var first = busy.RunAsync(Fetch(S(MacroAction.Wait, "100"), S(MacroAction.LeftClick)));
var second = await busy.RunAsync(Helmet());
await first;
Check("one at a time", second is null && fake2.Log == "left", fake2.Log);

Check("keys the game uses are refused",
    new[] { 0x02, 0x11, 0x39, 0x1C, 0x35, 0x3C, 0x29, 0x2A, 0x01 }.All(c =>
        MacroKeys.WhyNotATrigger(new MacroKey(c, false), new MacroKey(0x29, false), new MacroKey(0x2A, false)) is not null));
Check("F6 and Z are fine",
    new[] { 0x40, 0x2C }.All(c => MacroKeys.WhyNotATrigger(new MacroKey(c, false), new MacroKey(0x29, false), new MacroKey(0x2A, false)) is null));

// What SendInput is handed must have Windows' size, or nothing is ever sent.
var input = typeof(MacroRunner).Assembly.GetType("RogueToolbox.InputSender")!.GetNestedType("Input", System.Reflection.BindingFlags.NonPublic)!;
Check("input structure is 40 bytes", Marshal.SizeOf(input) == 40, Marshal.SizeOf(input).ToString());

// Saved and read back the same.
var store = new MacroStore { Macros = [Helmet()] };
var json = System.Text.Json.JsonSerializer.Serialize(store);
var back = System.Text.Json.JsonSerializer.Deserialize<MacroStore>(json)!;
Check("keys survive saving", back.InventoryKey == store.InventoryKey && back.Macros[0].Steps.Count == 3, json);
    }
}
