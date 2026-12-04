namespace RogueToolbox;

/// <summary>Keeping the app's window on top, and the key that brings it to the front.</summary>
public partial class MainWindow
{
    private InputSender _frontSender = null!;

    private void SetUpFront(InputSender sender)
    {
        _frontSender = sender;
        Topmost = _config.KeepOnTop;
        AppSettings.SetupWindow(_config, _macros, SaveConfig, SaveMacros, onTop => Topmost = onTop);
    }
}
