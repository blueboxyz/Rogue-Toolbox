using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using RogueToolbox;
using static Support;

/// <summary>The exe's self update against a pretend GitHub and made-up files.</summary>
static class UpdateTests
{
    private sealed class Pretend(string json, byte[] file) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = request.RequestUri!.Host == "api.github.com" ? new StringContent(json) : new ByteArrayContent(file),
            });
    }

    public static async Task Run()
    {
        var bytes = Encoding.UTF8.GetBytes("the new program");
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        string Json(string tag, string digest, string url = Release.Downloads + "v/RogueToolbox.exe") =>
            $$"""{"tag_name":"{{tag}}","assets":[{"name":"RogueToolbox.exe","browser_download_url":"{{url}}","digest":"sha256:{{digest}}"}]}""";

        Check("release is read", Release.Parse(Json("v1.2.0", hash)) is { Version: { Minor: 2 } });
        Check("a download from elsewhere is refused", Release.Parse(Json("v1.2.0", hash, "https://example.invalid/RogueToolbox.exe")) is null);
        Check("another repository's release is refused",
            Release.Parse(Json("v1.2.0", hash, "https://github.com/someone/else/releases/download/v1.2.0/RogueToolbox.exe")) is null);
        Check("nonsense is refused", Release.Parse("{\"message\":\"Not Found\"}") is null && Release.Parse("<html>") is null);

        var folder = Directory.CreateTempSubdirectory("RogueToolbox-update-").FullName;
        try
        {
            var exe = Path.Combine(folder, "RogueToolbox.exe");
            async Task<(bool Found, bool Installed, string Now)> Try(string json)
            {
                File.WriteAllText(exe, "old");
                using var http = new HttpClient(new Pretend(json, bytes));
                var updater = new SelfUpdater(http, exe, new Version(1, 0, 0));
                var found = await updater.CheckAsync(default);
                var installed = found is not null && await updater.InstallAsync(found, _ => { }, default);
                var now = File.ReadAllText(exe);
                updater.CleanUp();
                return (found is not null, installed, now);
            }

            var same = await Try(Json("v1.0.0", hash));
            Check("same version: nothing to do", !same.Found && same.Now == "old");
            var newer = await Try(Json("v1.0.1", hash));
            Check("a newer one replaces the exe", newer.Installed && newer.Now == "the new program", newer.Now);
            Check("nothing is left behind", Directory.GetFiles(folder).Length == 1);
            var wrong = await Try(Json("v1.0.1", new string('0', 64)));
            Check("a file that does not match its checksum is not installed", !wrong.Installed && wrong.Now == "old", wrong.Now);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
