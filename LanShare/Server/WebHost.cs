using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using LanShare.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using QRCoder;

namespace LanShare.Server;

public class WebHost
{
    private WebApplication? _app;
    public string BaseUrl { get; private set; } = "";
    public string LanUrl { get; private set; } = "";

    public async Task StartAsync()
    {
        var port = GetFreePort();
        var lanIp = GetLanIp() ?? "localhost";
        BaseUrl = $"http://localhost:{port}";
        LanUrl  = $"http://{lanIp}:{port}";
        var lanUrl = LanUrl;

        var wwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
        builder.WebHost.ConfigureKestrel(o =>
        {
            o.Limits.MaxRequestBodySize = null; // 单请求不限(分块本身受 chunk 大小限制)
        });
        builder.Services.AddSingleton<TextStore>();
        builder.Services.AddSingleton<FileStore>();
        builder.Services.AddSingleton<WsHub>();

        _app = builder.Build();

        _app.UseWebSockets();
        _app.UseDefaultFiles(new DefaultFilesOptions
        {
            FileProvider = new PhysicalFileProvider(wwwroot)
        });
        _app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(wwwroot)
        });

        MapApi(_app, lanUrl);
        _app.MapFileEndpoints();

        _ = _app.RunAsync();
        await Task.Delay(200);
    }

    public async Task StopAsync()
    {
        if (_app is not null) await _app.StopAsync();
    }

    private static void MapApi(WebApplication app, string lanUrl)
    {
        app.MapGet("/api/info", () => Results.Json(new
        {
            deviceName = Environment.MachineName,
            platform = "Windows",
            lanUrl,
            time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        }));

        app.MapGet("/api/qrcode", () =>
        {
            using var gen = new QRCodeGenerator();
            using var data = gen.CreateQrCode(lanUrl, QRCodeGenerator.ECCLevel.Q);
            var png = new PngByteQRCode(data).GetGraphic(10);
            return Results.File(png, "image/png");
        });

        app.MapGet("/api/texts", (TextStore store) =>
            Results.Json(store.All()));

        app.MapPost("/api/texts", async (HttpContext ctx, TextStore store, WsHub hub) =>
        {
            var body = await JsonSerializer.DeserializeAsync<CreateTextDto>(ctx.Request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (body is null || string.IsNullOrWhiteSpace(body.Content))
                return Results.BadRequest(new { error = "content required" });

            var from = string.IsNullOrWhiteSpace(body.FromDevice) ? "Web" : body.FromDevice!;
            var msg = store.Add(body.Content, from);
            await hub.BroadcastAsync(new { type = "text.created", data = msg });
            return Results.Json(msg);
        });

        app.MapDelete("/api/texts/{id}", async (string id, TextStore store, WsHub hub) =>
        {
            if (!store.Delete(id)) return Results.NotFound();
            await hub.BroadcastAsync(new { type = "text.deleted", data = new { id } });
            return Results.Ok();
        });

        app.Map("/ws", async (HttpContext ctx, WsHub hub) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = 400;
                return;
            }
            var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            await hub.HandleAsync(ws, ctx.RequestAborted);
        });
    }

    private record CreateTextDto(string Content, string? FromDevice);

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string? GetLanIp()
    {
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var props = ni.GetIPProperties();
            foreach (var ip in props.UnicastAddresses)
            {
                if (ip.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var s = ip.Address.ToString();
                if (s.StartsWith("169.254")) continue;
                return s;
            }
        }
        return null;
    }
}
