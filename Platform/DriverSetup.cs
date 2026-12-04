using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace RogueToolbox;

/// <summary>
/// Installs and uninstalls the Interception driver with its own installer, which comes with the app. Windows asks
/// you to allow it (it runs as admin), and the driver only starts or stops after a restart.
/// The installer and library are only used if they are exactly the files the app was built with: a changed file
/// (a tampered download, say) is refused, never run.
/// </summary>
public static class DriverSetup
{
    public const string Installer = "install-interception.exe";

    // Interception v1.0.1, as released by its author.
    public const string InstallerSha256 = "e137863a79da797f08e7a137280ff2a123809044a888fd75ce9c973198915abe";
    public const string LibrarySha256 = "ab88164c11b1b48488772d4c3bfaa4509d5b0ae9dbc5a691dc4f96f0260443c8";

    private const string MouseClass = @"SYSTEM\CurrentControlSet\Control\Class\{4D36E96F-E325-11CE-BFC1-08002BE10318}";

    /// <summary>Whether Windows has the driver set up on the mouse, running or waiting for a restart.</summary>
    public static bool Installed()
    {
        using var key = Registry.LocalMachine.OpenSubKey(MouseClass);
        return key?.GetValue("UpperFilters") is string[] filters && filters.Contains("mouse", StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether the file next to the exe is exactly the expected one.</summary>
    public static bool Genuine(string name, string sha256)
    {
        var path = Path.Combine(AppContext.BaseDirectory, name);
        if (!File.Exists(path)) return false;
        using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(file)) == sha256;
    }

    /// <summary>Runs the installer, waiting for it. Returns what went wrong, or null.</summary>
    public static async Task<string?> Run(bool install)
    {
        if (!Genuine(Installer, InstallerSha256)) return "The driver installer that came with the app is missing or has been changed, so it was not run.";
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, Installer), install ? "/install" : "/uninstall")
        {
            UseShellExecute = true,
            Verb = "runas",   // Windows asks you first
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        try
        {
            using var process = Process.Start(start);
            if (process is null) return "The driver installer did not start.";
            await process.WaitForExitAsync();
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return "Cancelled: Windows was not allowed to run the driver installer.";
        }
        if (Installed() != install) return $"The driver installer ran, but the driver is still {(install ? "not installed" : "installed")}.";
        return null;
    }
}
