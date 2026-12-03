using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RogueToolbox;
using RogueToolbox.Server;
using RogueToolbox.Sharing;
using static Support;

/// <summary>Instances and their logs, reading a drawn health bar, and sharing through a real local server.</summary>
static class SharingTests
{
    public static async Task Run()
    {
        Logs();
        Bars();
        Board();
        await ThroughTheServer();
        await AnOpenServer();
    }

    private static void Logs()
    {
        string[] names =
        [
            "0.1_20261202T205920Z_Player_A_CrashHandler_last.log", "0.1_20261202T205920Z_Player_A_last.log",
            "0.1_20261202T211000Z_Player_B_last.log",
        ];
        var started = new DateTime(2026, 12, 2, 20, 59, 17, DateTimeKind.Utc);
        Check(InstanceLogs.Pick(names, started) == names[1], "an instance gets the log named after its start");
        Check(InstanceLogs.Pick(names, started.AddMinutes(5)) is null, "no log near the start time: none");

        var folder = System.IO.Directory.CreateTempSubdirectory("rhlog").FullName;
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder, names[1]), "x ! Joining game 'server-one' place 5208655184 at 0\n");
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder, names[2]), "x ! Joining game 'server-two' place 3541987450 at 0\n");
        var session = new RobloxSession(folder, started);
        session.Refresh();
        Check(session.Server == "server-one" && session.Place == RogueLineage.Gaia, "follows its own log, not the newest");
        System.IO.File.AppendAllText(System.IO.Path.Combine(folder, names[1]), "x leaveUGCGameInternal\n");
        session.Refresh();
        Check(session.Server is null, "no game server after leaving");
        System.IO.Directory.Delete(folder, true);

        ObservedInstances.Pick([]);
        Check(ObservedInstances.Includes(1), "none picked: every instance");
        ObservedInstances.Pick([2]);
        Check(!ObservedInstances.Includes(1) && ObservedInstances.Includes(2), "only the picked instance");
        ObservedInstances.Pick([]);
    }

    /// <summary>A bar drawn with the colours and sizes measured in the game.</summary>
    private static BitmapSource Drawn(double health, int barWidth = 410)
    {
        const int width = 800, height = 200;
        var pixels = new byte[width * height * 4];
        void Fill(int x, int y, int w, int h, byte r, byte g, byte b)
        {
            for (var row = y; row < y + h; row++)
                for (var column = x; column < x + w; column++)
                    (pixels[(row * width + column) * 4], pixels[(row * width + column) * 4 + 1], pixels[(row * width + column) * 4 + 2]) = (b, g, r);
        }
        Fill(0, 0, width, height, 173, 184, 118);
        var left = (width - barWidth) / 2;
        Fill(left, 60, barWidth, 2, 205, 172, 138);
        Fill(left, 88, barWidth, 2, 205, 172, 138);
        Fill(left + 4, 62, barWidth - 8, 26, 84, 67, 75);
        Fill(left + 4, 62, (int)Math.Round((barWidth - 8) * health), 26, 175, 45, 46);
        return BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
    }

    private static void Bars()
    {
        foreach (var percent in new[] { 100, 75, 40, 5, 0 })
        {
            var found = HealthBarFinder.Find(Drawn(percent / 100.0));
            Check(found is not null && Math.Abs(found.Percent - percent) <= 1, $"drawn health bar at {percent}%: {found?.Percent}");
        }
        Check(HealthBarFinder.Find(Drawn(0.5, barWidth: 100)) is null, "a short frame is not the health bar");
    }

    private static void Board()
    {
        var board = new RoomBoard();
        var start = TimeSpan.FromSeconds(1);
        Check(board.Update(new("room", "a", "Anna", 90), start)!.Others.Count == 0, "alone in a room");
        var seen = board.Update(new("room", "b", "Bo\nb", null), start)!.Others;
        Check(seen is [{ Name: "Anna", Hp: 90 }], "the second sees the first");
        Check(board.Update(new("other room", "c", "C", 1), start)!.Others.Count == 0, "rooms are apart");
        Check(board.Update(new("room", "a", "Anna", 40), start)!.Others is [{ Name: "Bob", Hp: null }], "names are cleaned");
        Check(board.Update(new("room", "a", "Anna", 40), start + RoomBoard.Forgotten * 2)!.Others.Count == 0, "the silent are forgotten");
        Check(board.Update(new("room", "a", "Anna", 101), start) is null, "impossible health is refused");
        for (var i = 0; i < RoomBoard.MostMembers; i++) board.Update(new("full", "m" + i, "n", 1), start);
        Check(board.Update(new("full", "late", "n", 1), start) is null, "a full room takes no more");
        Check(ShareKeys.Room("code", "x") == ShareKeys.Room(" code ", "x") && ShareKeys.Room("code", "x") != ShareKeys.Room("code", "y")
              && ShareKeys.Room("code", "x") != ShareKeys.Room("kod", "x"), "a room needs the same code and game server");

        var crowded = new RoomBoard();
        for (var i = 0; i < RoomBoard.MostPerCaller; i++) crowded.Update(new("r" + i, "m" + i, "n", 1), start, "one");
        Check(crowded.Update(new("more", "late", "n", 1), start, "one") is null, "one address can't fill the server");
        Check(crowded.Update(new("r0", "m0", "n", 2), start, "one") is not null && crowded.Update(new("more", "b", "n", 1), start, "two") is not null,
            "those already there, and other addresses, go on");
        Check(crowded.Update(new("more", "late", "n", 1), start + RoomBoard.Forgotten * 2, "one") is not null, "the places are freed again");
        Check(ShareKeys.NewCode() is { Length: 16 } code && code != ShareKeys.NewCode(), "new room codes are long and differ");
        var home = Caller.Of("2001:db8:1:2::1", null);
        Check(home == Caller.Of("2001:db8:1:2:ffff::9", null) && home != Caller.Of("2001:db8:1:3::1", null)
              && Caller.Of("203.0.113.5", null) == "203.0.113.5", "an IPv6 block counts as one address");

        var game = new Int32Rect(100, 50, 1920, 1080);
        var canvas = AllyBoxes.Canvas(game, 1);
        var boxes = AllyBoxes.Build([new("a", "Anna", 40), new("b", "Bob", null)], game, 1);
        Check(boxes.Count == 2 && boxes[0].Part == 0.4 && boxes[1].Label.EndsWith('?') && boxes[1].Rect.Y > boxes[0].Rect.Y
              && boxes.All(b => b.Rect.Y + b.Rect.Height <= canvas.Y + canvas.Height), "ally bars stack inside their window");
    }

    private static async Task ThroughTheServer()
    {
        Check(ShareClient.TryAddress(new ShareSettings().Server, out var open) && open.Scheme == "https", "the filled in address is usable");
        Check(ShareClient.TryAddress("hp.example.com", out var added) && added.Scheme == "https", "an address without scheme is https");
        Check(!ShareClient.TryAddress("http://example.com", out _) && !ShareClient.TryAddress("", out _), "plain http only for this PC");

        const string password = "lösenord-123";
        await using var server = HpServer.Build(password, "http://127.0.0.1:0");
        await server.StartAsync();
        ShareClient.TryAddress(server.Urls.First(), out var address);
        using var client = new ShareClient(address, password);
        using var stranger = new ShareClient(address, "something else");

        var clock = TimeSpan.FromSeconds(10);
        // Two apps, each with one Roblox, as two players would have.
        var anna = new HealthShare(_ => Task.FromResult<int?>(80), client.SendAsync);
        var bo = new HealthShare(_ => Task.FromResult<int?>(35), client.SendAsync);
        SharingInstance[] first = [new(new RobloxWindow(1, 11, DateTime.UtcNow), "server")];
        SharingInstance[] second = [new(new RobloxWindow(2, 22, DateTime.UtcNow), "server")];
        await anna.TickAsync(first, "code", "Anna", () => clock);
        await bo.TickAsync(second, "code", "Bo", () => clock);
        await anna.TickAsync(first, "code", "Anna", () => clock);
        Check(anna.OthersFor(11, clock) is [{ Name: "Bo", Hp: 35 }] && bo.OthersFor(22, clock) is [{ Name: "Anna", Hp: 80 }],
            "two players see each other's health");
        Check(anna.OthersFor(11, clock + TimeSpan.FromSeconds(10)).Count == 0, "old news is not shown");

        var wrong = await stranger.SendAsync(new ShareUpdate(ShareKeys.Room("code", "server"), "x", "X", 1));
        Check(wrong.Others is null && wrong.Error == "wrong password", "the wrong password sees nothing");
        for (var i = 0; i < 10; i++) wrong = await stranger.SendAsync(new ShareUpdate("r", "x", "X", 1));
        Check(wrong.Error?.StartsWith("too many") == true, "guessing is slowed down");
        await server.StopAsync();
    }

    private static async Task AnOpenServer()
    {
        await using var server = HpServer.Build("", "http://127.0.0.1:0");
        await server.StartAsync();
        ShareClient.TryAddress(server.Urls.First(), out var address);
        using var client = new ShareClient(address, "");
        var room = ShareKeys.Room("code", "server");
        await client.SendAsync(new ShareUpdate(room, "a", "Anna", 70));
        var seen = await client.SendAsync(new ShareUpdate(room, "b", "Bo", 20));
        Check(seen.Others is [{ Name: "Anna", Hp: 70 }], "an open server needs no password");

        var last = seen;
        for (var i = 0; i < HpServer.RequestsPerTenSeconds && last.Error is null; i++)
            last = await client.SendAsync(new ShareUpdate(room, "b", "Bo", 20));
        Check(last.Error?.StartsWith("too many") == true, "a flood from one address is stopped");
        await server.StopAsync();
    }
}
