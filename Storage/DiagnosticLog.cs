using System.IO;

namespace RogueToolbox;

/// <summary>
/// A small local record of why the overlay is or isn't showing, written only when that changes. It holds
/// window sizes and yes/no states, nothing from the game or the user, and the app's own errors.
/// </summary>
public class DiagnosticLog
{
    private const long MaximumBytes = 200_000;

    public static readonly string FilePath = AppFolder.File("diagnostics.log");

    private string _last = "";
    private static string _lastProblem = "";
    private static readonly object Gate = new();

    public void Write(string state)
    {
        if (state == _last) return;
        _last = state;
        Append(state);
    }

    /// <summary>Something went wrong. The same problem twice in a row is written once. From any thread.</summary>
    public static void Problem(string text)
    {
        lock (Gate)
        {
            if (text == _lastProblem) return;
            _lastProblem = text;
        }
        Append("PROBLEM " + text);
    }

    private static void Append(string line)
    {
        lock (Gate)
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            // Start again rather than grow for ever.
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaximumBytes) File.Delete(FilePath);
            File.AppendAllText(FilePath, $"{DateTime.Now:MM-dd HH:mm:ss}  {line}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging must never get in the way.
        }
    }
}
