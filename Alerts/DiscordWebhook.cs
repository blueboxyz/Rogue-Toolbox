using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace RogueToolbox;

/// <summary>Posts a line to a Discord channel through its webhook. Only the words given are sent.</summary>
public class DiscordWebhook(HttpMessageHandler? handler = null)
{
    private static readonly string[] Hosts = ["discord.com", "discordapp.com", "ptb.discord.com", "canary.discord.com"];
    private readonly HttpClient _http = new(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>A webhook address of Discord's own, over https. Nothing is ever sent anywhere else.</summary>
    public static bool IsValid(string address) =>
        Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
        && Hosts.Contains(uri.Host) && uri.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.Ordinal);

    private static MultipartFormDataContent Multipart(string json, byte[] picture)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(json, Encoding.UTF8, "application/json"), "payload_json");
        var file = new ByteArrayContent(picture);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(file, "files[0]", "screenshot.png");
        return form;
    }

    /// <param name="picture">A PNG to attach, or null.</param>
    /// <returns>Null when it was delivered, otherwise why not. The address is never part of that.</returns>
    public async Task<string?> SendAsync(string address, string message, byte[]? picture = null)
    {
        if (!IsValid(address)) return "That is not a Discord webhook address.";
        // No mentions: nothing in the text may ping anyone.
        var body = JsonSerializer.Serialize(new { content = message, allowed_mentions = new { parse = Array.Empty<string>() } });
        try
        {
            using HttpContent content = picture is null ? new StringContent(body, Encoding.UTF8, "application/json") : Multipart(body, picture);
            using var answer = await _http.PostAsync(address.Trim(), content);
            return answer.IsSuccessStatusCode ? null : $"Discord answered {(int)answer.StatusCode}.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return "Discord could not be reached.";
        }
    }
}
