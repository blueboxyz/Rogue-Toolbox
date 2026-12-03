using System.Diagnostics;
using RogueToolbox.Sharing;

namespace RogueToolbox.Server;

/// <summary>The web service: one address to send your health to, which answers with the others'.</summary>
public static class HpServer
{
    public const int WrongPerMinute = 10;

    /// <summary>One Roblox sends 25 times in 10 s: room for a household's worth, and no more.</summary>
    public const int RequestsPerTenSeconds = 250;

    /// <param name="password">Empty: open to anyone, who then only sees those with the same room code.</param>
    /// <param name="listen">Only this PC by default: the Cloudflare tunnel brings the outside world in.</param>
    public static WebApplication Build(string password, string listen)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(listen);
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = 2048;
            k.Limits.MaxConcurrentConnections = 500;
        });
        builder.Logging.SetMinimumLevel(LogLevel.Warning);   // no line per request, and nothing about players
        var app = builder.Build();
        var board = new RoomBoard();
        var clock = Stopwatch.StartNew();
        var requests = new CallerLimit(RequestsPerTenSeconds, TimeSpan.FromSeconds(10));
        var wrong = new CallerLimit(WrongPerMinute, TimeSpan.FromMinutes(1));

        app.MapGet("/", () => "Rogue Toolbox sharing server");
        app.MapPost("/sync", (HttpRequest request, ShareUpdate update) =>
        {
            var caller = Caller.Of(request.Headers["CF-Connecting-IP"].FirstOrDefault(), request.HttpContext.Connection.RemoteIpAddress);
            var now = clock.Elapsed;
            var tooMany = Results.StatusCode(StatusCodes.Status429TooManyRequests);
            if (requests.IsFull(caller, now) || wrong.IsFull(caller, now)) return tooMany;
            requests.Add(caller, now);
            if (password.Length > 0 && !ShareKeys.HeaderMatches(request.Headers.Authorization.ToString(), password))
            {
                wrong.Add(caller, now);
                return Results.Unauthorized();
            }
            return board.Update(update, now, caller) is { } reply ? Results.Ok(reply) : Results.BadRequest();
        });
        return app;
    }
}
