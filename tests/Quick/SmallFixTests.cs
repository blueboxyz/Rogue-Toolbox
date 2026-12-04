using System.IO;
using RogueToolbox;
using static Support;

/// <summary>Small fixes from the audit: a locked settings file, forgetting closed Roblox windows.</summary>
static class SmallFixTests
{
    public static void Run()
    {
        // A settings file held by another program for a moment is read once it is let go.
        var tries = 0;
        var waited = TimeSpan.Zero;
        var text = SettingsFile.Read("config.json", _ => ++tries < 3 ? throw new IOException("in use") : "{}", t => waited += t);
        Check("a briefly locked settings file is read after a wait", text == "{}" && tries == 3 && waited > TimeSpan.Zero, $"{tries} tries");

        // One that stays locked stops the start instead of starting from empty settings.
        tries = 0;
        var busy = false;
        try { SettingsFile.Read("config.json", _ => { tries++; throw new UnauthorizedAccessException(); }, _ => { }); }
        catch (SettingsFileBusyException) { busy = true; }
        Check("a settings file that stays locked is reported, not skipped", busy && tries == 10, $"{tries} tries");

        // A missing file is not waited for.
        tries = 0;
        var missing = false;
        try { SettingsFile.Read("config.json", _ => { tries++; throw new FileNotFoundException(); }, _ => { }); }
        catch (FileNotFoundException) { missing = true; }
        Check("a missing settings file is not waited for", missing && tries == 1);

        // Closed Roblox windows are forgotten, so a new one with a reused process id starts afresh.
        var sessions = new InstanceSessions();
        sessions.For(new RobloxWindow(IntPtr.Zero, 1001, DateTime.UtcNow));
        sessions.For(new RobloxWindow(IntPtr.Zero, 1002, DateTime.UtcNow));
        sessions.KeepOnly([1002]);
        Check("closed Roblox windows are forgotten", sessions.Count == 1, $"{sessions.Count} kept");
    }
}
