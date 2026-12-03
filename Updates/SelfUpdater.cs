using System.IO;
using System.Net.Http;
using System.Security.Cryptography;

namespace RogueToolbox;

/// <summary>
/// Replaces the downloaded exe with a newer one from the project's GitHub releases. A running exe can be
/// renamed but not overwritten, so the old one is moved aside and removed at the next start.
/// </summary>
public sealed class SelfUpdater(HttpClient http, string exe, Version current)
{
    private const string Latest = "https://api.github.com/repos/blueboxyz/Rogue-Toolbox/releases/latest";

    private string Old => exe + ".old";
    private string New => exe + ".new";

    /// <summary>Removes what an earlier update left behind.</summary>
    public void CleanUp()
    {
        foreach (var file in new[] { Old, New })
            try { File.Delete(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }   // next time
    }

    /// <returns>A newer release, or null: up to date, none published, or no way to ask.</returns>
    public async Task<Release?> CheckAsync(CancellationToken stop)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
            request.Headers.UserAgent.ParseAdd("RogueToolbox");
            using var response = await http.SendAsync(request, stop);
            if (!response.IsSuccessStatusCode) return null;
            return Release.Parse(await response.Content.ReadAsStringAsync(stop)) is { } found && found.Version > current ? found : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Downloads the release and puts it where the exe is. On any failure the exe stays as it was.</summary>
    /// <param name="progress">Told how far along, 0 to 1.</param>
    /// <returns>True when the exe is now the new one.</returns>
    public async Task<bool> InstallAsync(Release release, Action<double> progress, CancellationToken stop)
    {
        try
        {
            using (var response = await http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, stop))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength ?? 0;
                await using var from = await response.Content.ReadAsStreamAsync(stop);
                await using var to = File.Create(New);
                var buffer = new byte[128 * 1024];
                long done = 0;
                int read;
                while ((read = await from.ReadAsync(buffer, stop)) > 0)
                {
                    await to.WriteAsync(buffer.AsMemory(0, read), stop);
                    done += read;
                    if (total > 0) progress((double)done / total);
                }
            }

            await using (var file = File.OpenRead(New))
                if (!Convert.ToHexString(await SHA256.HashDataAsync(file, stop)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    return false;

            File.Move(exe, Old, overwrite: true);
            try
            {
                File.Move(New, exe);
            }
            catch
            {
                File.Move(Old, exe);
                throw;
            }
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(New); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
