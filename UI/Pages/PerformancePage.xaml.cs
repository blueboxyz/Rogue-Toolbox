using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The processor use in words, and the two graphs.</summary>
public partial class PerformancePage : UserControl
{
    public PerformancePage() => InitializeComponent();

    /// <summary>Draws the newest readings, when the graphs can be seen.</summary>
    public void ShowHistory(PerformanceHistory history)
    {
        if (!IsVisible) return;
        CpuGraph.Show(history, sample => sample.Cpu, "0.0", "%", smallestTop: 5);
        DelayGraph.Show(history, sample => sample.DelayMs, "0", "ms", smallestTop: 100);
    }

    public void ShowCpu(string text) => CpuText.Text = text;
}
