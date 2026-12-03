using RogueToolbox;
using static Support;

/// <summary>The processor use percentages.</summary>
static class CpuTests
{
    public static void Run()
    {
        static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
        static bool Near(double? value, double wanted) => value is { } v && Math.Abs(v - wanted) < 0.001;

        var cpu = new CpuUsage(4);
        cpu.Add(S(2), S(10), inGame: false);
        Check(Near(cpu.Now, 5) && Near(cpu.Average, 5), $"first reading covers the start: {cpu.Now}, {cpu.Average}");
        cpu.Add(S(4), S(11), inGame: true);
        Check(Near(cpu.Now, 50) && Near(cpu.Average, 100 * 4.0 / 11 / 4), $"now and average differ: {cpu.Now}, {cpu.Average}");
        Check(cpu.InGame is null, "the stretch where the game came to the front is not counted");
        cpu.Add(S(4.4), S(12), inGame: true);
        cpu.Add(S(4.6), S(13), inGame: true);
        Check(Near(cpu.InGame, 7.5), $"in game average: {cpu.InGame}");
        cpu.Add(S(8.6), S(14), inGame: false);
        cpu.Add(S(8.6), S(15), inGame: false);
        Check(Near(cpu.InGame, 7.5) && Near(cpu.Now, 0), $"outside the game it stays: {cpu.InGame}, now {cpu.Now}");
        cpu.Add(S(9), S(15), inGame: false);
        Check(Near(cpu.Now, 0), "a reading with no time passed is ignored");

        using var times = new ProcessTimes();
        var first = times.Read();
        var busy = System.Diagnostics.Stopwatch.StartNew();
        while (busy.ElapsedMilliseconds < 200) { }
        var second = times.Read();
        Check(first.Used > TimeSpan.Zero && second.Used > first.Used && second.Elapsed - first.Elapsed >= S(0.2),
            $"this process is read: {first} then {second}");
    }
}
