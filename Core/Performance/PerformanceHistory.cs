namespace RogueToolbox;

/// <summary>One short stretch: when it ended, the processor use in it and the longest the app took to respond.</summary>
public record PerformanceSample(TimeSpan At, double Cpu, double DelayMs, bool InGame);

/// <summary>The readings of the last few minutes, oldest first, for the graphs.</summary>
public class PerformanceHistory
{
    public static readonly TimeSpan Kept = TimeSpan.FromMinutes(5);

    private readonly Queue<PerformanceSample> _samples = new();

    public IReadOnlyCollection<PerformanceSample> Samples => _samples;

    public PerformanceSample? Newest { get; private set; }

    public void Add(PerformanceSample sample)
    {
        _samples.Enqueue(sample);
        Newest = sample;
        while (_samples.Peek().At < sample.At - Kept) _samples.Dequeue();
    }

    /// <summary>The top of a graph's scale: the next 1, 2 or 5 times a power of ten that holds the highest value.</summary>
    public static double Top(double highest, double smallest)
    {
        var wanted = Math.Max(highest, smallest);
        var power = Math.Pow(10, Math.Floor(Math.Log10(wanted)));
        return power * (wanted <= power ? 1 : wanted <= 2 * power ? 2 : wanted <= 5 * power ? 5 : 10);
    }
}
