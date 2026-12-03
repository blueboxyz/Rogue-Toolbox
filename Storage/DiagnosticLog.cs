using System.IO;

namespace RogueHelper;

/// <summary>
/// A small local record of why the overlay is or isn't showing, written only when that changes. It holds
/// window sizes and yes/no states, nothing from the game or the user.
/// </summary>
public class DiagnosticLog
{
    private const long MaximumBytes = 200_000;

    public static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RogueHelper", "diagnostics.log");

    private string _last = "";

    public void Write(string state)
    {
        if (state == _last) return;
        _last = state;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // Start again rather than grow for ever.
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaximumBytes) File.Delete(FilePath);
            File.AppendAllText(FilePath, $"{DateTime.Now:MM-dd HH:mm:ss}  {state}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging must never get in the way.
        }
    }
}
