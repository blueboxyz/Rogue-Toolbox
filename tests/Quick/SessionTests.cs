using System.Windows;
using RogueToolbox;
using static Support;

/// <summary>Which game is being played, from a made-up Roblox log.</summary>
static class SessionTests
{
    public static void Run()
    {
    // Which game: a made-up log, written bit by bit
    var logs = System.IO.Directory.CreateTempSubdirectory("rhlog").FullName;
    var session = new RobloxSession(logs) { ListEvery = TimeSpan.Zero };
    session.Refresh();
    Check(session.Place is null && session.Allows, "no log: unknown, still tracking");
    session.Chosen = 3541987450;
    Check(session.Place == 3541987450 && session.Description == "Rogue Lineage: Khei (ticked by you)", "a ticked place counts with no log");
    session.Chosen = null;
    var log = System.IO.Path.Combine(logs, "0.1_Player_A_last.log");
    void Write(string text) { System.IO.File.AppendAllText(log, text); session.Refresh(); }
    Write("x [FLog::Output] ! Joining game 'abc' place 3016661674 at 0\n");
    Check(!session.Allows, "main menu: not tracking");
    session.Chosen = 5208655184;
    Check(session.Allows && session.Place == 5208655184, "a tick overrules what the log says");
    session.Chosen = null;
    Write("x [FLog::Output] ! Joining game 'abc' place 5208");
    Check(session.Place == 3016661674, "half-written line is ignored");
    Write("655184 at 0\n");
    Check(session.Allows && session.Description == "Rogue Lineage: Gaia", "Gaia: tracking");
    Write("x ! Joining game 'abc' place 3541987450 at 0\n");
    Check(session.Allows && session.Description == "Rogue Lineage: Khei", "Khei: tracking");
    Write("x [FLog::SingleSurfaceApp] leaveUGCGameInternal\n");
    Check(!session.Allows && session.Place == 0, "left the game: not tracking");
    Write("x ! Joining game 'abc' place 99999999999999999999999 at 0\n");
    Check(!session.Allows && session.Place == 0, "a place number too big to read is skipped");
    Write("x ! Joining game 'abc' place 12345 at 0\n");
    Check(!session.Allows, "another game: not tracking");

    // The folder is listed at most every 2 s; new lines in the known log are still read every time.
    var slow = new RobloxSession(logs);
    for (var i = 0; i < 5; i++) slow.Refresh();
    Check(slow.Listings == 1 && !slow.Allows, $"newest log: folder listed once for 5 looks ({slow.Listings})");
    Write("x ! Joining game 'abc' place 5208655184 at 0\n");
    slow.Refresh();
    Check(slow.Listings == 1 && slow.Allows, "new lines are read without listing the folder again");

    // An instance's own log never changes, so its folder is not listed again once found.
    var started = new DateTime(2026, 12, 2, 20, 59, 17, DateTimeKind.Utc);
    System.IO.File.WriteAllText(System.IO.Path.Combine(logs, "0.1_20261202T205920Z_Player_A_last.log"), "x ! Joining game 's' place 5208655184 at 0\n");
    var own = new RobloxSession(logs, started) { ListEvery = TimeSpan.Zero };
    for (var i = 0; i < 5; i++) own.Refresh();
    Check(own.Listings == 1 && own.Server == "s", $"an instance's log is found once ({own.Listings} listings)");
    System.IO.Directory.Delete(logs, true);
    }
}
