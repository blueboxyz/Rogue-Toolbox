using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using RogueToolbox.Sharing;

namespace RogueToolbox;

/// <summary>The server's answer: the others, or what went wrong.</summary>
public record ShareResult(List<SharedPlayer>? Others, string? Error);

/// <summary>Sends updates to the sharing server.</summary>
public sealed class ShareClient : IDisposable
{
    private readonly HttpClient _http;

    /// <param name="password">Empty for an open server.</param>
    public ShareClient(Uri server, string password)
    {
        // No redirects: the password must only go where it was meant to.
        _http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { BaseAddress = server, Timeout = TimeSpan.FromSeconds(4) };
        if (password.Length > 0) _http.DefaultRequestHeaders.Add("Authorization", ShareKeys.Header(password));
    }

    /// <summary>Only https, so that the password can't be read on the way. Plain http is for this PC alone.</summary>
    public static bool TryAddress(string text, out Uri address)
    {
        text = text.Trim();
        if (text.Length > 0 && !text.Contains("://")) text = "https://" + text;
        return Uri.TryCreate(text.TrimEnd('/') + "/", UriKind.Absolute, out address!)
               && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp && address.IsLoopback);
    }

    public async Task<ShareResult> SendAsync(ShareUpdate update)
    {
        try
        {
            using var response = await _http.PostAsJsonAsync("sync", update);
            if (response.StatusCode == HttpStatusCode.Unauthorized) return new(null, "wrong password");
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return new(null, "too many requests or wrong passwords: wait a minute");
            if (response.StatusCode == HttpStatusCode.BadRequest) return new(null, "the server refused: the room may be full");
            if (!response.IsSuccessStatusCode) return new(null, $"the server answered {(int)response.StatusCode}");
            return await response.Content.ReadFromJsonAsync<ShareReply>() is { Others: { } others }
                ? new(others, null) : new(null, "the server's answer made no sense");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or ObjectDisposedException)
        {
            return new(null, "can't reach the server");
        }
    }

    public void Dispose() => _http.Dispose();
}
