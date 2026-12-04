using System.IO;

namespace RogueToolbox;

/// <summary>A settings file that another program (OneDrive, antivirus) holds open right now.</summary>
public sealed class SettingsFileBusyException(string path, Exception inner)
    : IOException($"{Path.GetFileName(path)} is in use by another program (OneDrive or antivirus, maybe).", inner)
{
    public string FilePath { get; } = path;
}

/// <summary>Reads a settings file, waiting a moment if another program has it open.</summary>
public static class SettingsFile
{
    private const int Tries = 10;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// The file's text. Throws <see cref="SettingsFileBusyException"/> if it stays locked: carrying on with empty
    /// settings would save them over yours later.
    /// </summary>
    public static string Read(string path, Func<string, string>? read = null, Action<TimeSpan>? wait = null)
    {
        read ??= File.ReadAllText;
        wait ??= Thread.Sleep;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return read(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       && ex is not FileNotFoundException and not DirectoryNotFoundException)
            {
                if (attempt >= Tries) throw new SettingsFileBusyException(path, ex);
                wait(Pause);
            }
        }
    }
}
