using System.Windows;
using RogueToolbox;
using static Support;

/// <summary>The auto clicker with a pretend button. Real timing, nothing really clicked.</summary>
static class ClickerTests
{
    public static async Task Run()
    {
// The auto clicker, with a pretend button. Real timing, nothing really clicked.
var button = new Button();
var clicks = new ClickerSettings { Enabled = true };
var focused = true;
var overGame = true;
var clicker = new AutoClicker(button, clicks, () => focused, () => overGame);

clicker.Press(); await Task.Delay(100); clicker.Release(); await Task.Delay(300);
Check("a normal click stays one click", button.Downs == 0 && !clicker.Clicking, button.Downs.ToString());

foreach (var rate in new[] { 30, 60, 100 })
{
    clicks.ClicksPerSecond = rate;
    clicker.Press(); await Task.Delay(300);
    var from = button.Downs; var clock = System.Diagnostics.Stopwatch.StartNew();
    await Task.Delay(1500);
    var got = (button.Downs - from) / clock.Elapsed.TotalSeconds;
    Check($"holding at {rate} a second", got > rate * 0.93 && got < rate * 1.07 && clicker.Clicking, got.ToString("0.0"));
    Console.WriteLine($"     measured {got:0.0} a second");
    clicker.Release(); await Task.Delay(60);
    var after = button.Downs;
    await Task.Delay(300);
    Check($"letting go stops it ({rate})", button.Downs == after && !clicker.Clicking && !button.IsDown);
}

clicks.ClicksPerSecond = 30;
overGame = false; clicker.Press(); await Task.Delay(400);
var none = button.Downs;
overGame = true; await Task.Delay(200);
Check("pressed outside the game: stays off", button.Downs == none);
clicker.Release();
clicker.Press(); await Task.Delay(400); overGame = false; await Task.Delay(100);
var paused = button.Downs; await Task.Delay(200);
Check("mouse leaves the game: pauses", button.Downs == paused);
overGame = true; await Task.Delay(200);
Check("and carries on when it returns", button.Downs > paused);
focused = false; await Task.Delay(100);
var lost = button.Downs; focused = true; await Task.Delay(300);
Check("focus lost: stops until pressed again", button.Downs == lost && !clicker.Clicking);
clicker.Release();
clicker.Press(); await Task.Delay(250); clicker.Press(); await Task.Delay(400); clicker.Release(); await Task.Delay(100);
var end = button.Downs; await Task.Delay(300);
Check("pressing twice leaves no second clicker behind", button.Downs == end);
clicks.Enabled = false; clicker.Press(); await Task.Delay(400);
Check("disabled: nothing", button.Downs == end);
    }
}
