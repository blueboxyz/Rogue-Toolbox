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
    var session = new RobloxSession(logs);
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
    Write("x ! Joining game 'abc' place 12345 at 0\n");
    Check(!session.Allows, "another game: not tracking");
    System.IO.Directory.Delete(logs, true);
    }
}
