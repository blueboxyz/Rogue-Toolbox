using System.Windows.Media;

namespace RogueToolbox;

/// <summary>The sizes you picked for the overlay's parts and this window.</summary>
public partial class MainWindow
{
    private void SetUpSizes()
    {
        Clicker.SetupSize(_config.Sizes, SaveConfig);
        AppSettings.SetupSizes(_config.Sizes, SaveConfig, ApplyWindowSize);
        ApplyWindowSize();
    }

    private void ApplyWindowSize()
    {
        var size = _config.Sizes.Window / 100.0;
        Root.LayoutTransform = size == 1 ? Transform.Identity : new ScaleTransform(size, size);
    }
}
