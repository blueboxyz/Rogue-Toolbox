using System.Reflection;
using System.Windows;
using RogueToolbox;
using static Support;

/// <summary>Holding F: only the perfect block is reported.</summary>
static class BlockingTests
{
    public static void Run()
    {
var type = Assembly.Load("RogueToolbox").GetType("RogueToolbox.GameInput", true)!;
var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
var input = Activator.CreateInstance(type, flags, null,
    [(Func<bool>)(() => true), (Func<Int32Rect[]>)(() => []), (Func<int, int, bool, bool>)((_, _, _) => false)], null)!;
var seen = new List<string>();
foreach (var name in new[] { "LeftClick", "RightClick", "Dash", "Jump", "PerfectBlock", "RightRelease" })
    type.GetEvent(name)!.AddEventHandler(input, (Action)(() => seen.Add(name)));
type.GetEvent("SlotPressed")!.AddEventHandler(input, (Action<int>)(i => seen.Add("Slot" + i)));
void Call(string method, params object[] a) => type.GetMethod(method, flags)!.Invoke(input, a);
void Key(int scan) => Call("OnKey", 0, scan, false);
void Everything() { Call("OnClick", 5, 5, false); Call("OnClick", 5, 5, true); Key(0x13); Key(0x10); Key(0x39); Key(0x02); }
void Expect(string what, string wanted)
{
    var got = string.Join(",", seen); seen.Clear();
    Check(got == wanted, $"{what}: {got}");
}
Everything(); Expect("not blocking", "LeftClick,RightClick,RightClick,Dash,Jump,Slot0");
Key(0x21); Expect("F down", "PerfectBlock");
Everything(); Expect("holding F", "Slot0");
Call("OnKeyReleased", 0x13); Expect("R released while blocking", "RightRelease");
Call("OnKeyReleased", 0x21); Everything(); Expect("F released", "LeftClick,RightClick,RightClick,Dash,Jump,Slot0");
Key(0x35); Key(0x21); Key(0x0D); Call("OnKey", 0x0D, 0x1C, false); seen.Clear();
Everything(); Expect("F typed in chat doesn't block", "LeftClick,RightClick,RightClick,Dash,Jump,Slot0");
    }
}
