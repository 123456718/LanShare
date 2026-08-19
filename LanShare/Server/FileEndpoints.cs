using System.IO;
using System.Text.Json;
using LanShare.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LanShare.Server;

public static class FileEndpoints
{
    public static void MapFileEndpoints(this WebApplication app)
    {
        // 列表(倒序)
        app.MapGet("/api/files", (FileStore store) =>
            Results.Json(store.All()));

        // 初始化上传
        app.MapPost("/api/files/init", async (HttpContext ctx, FileStore store, WsHub hub) =>
        {
            var dto = await JsonSerializer.DeserializeAsync<InitDto>(ctx.Request.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (dto is null || string.IsNullOrWhiteSpace(dto.Name) || dto.Size < 0)
                return Results.BadRequest(new { error = "invalid" });

            var from = string.IsNullOrWhiteSpace(dto.FromDevice) ? "Web" : dto.FromDevice!;
            var item = store.Create(dto.Name!, dto.Size, dto.Mime ?? "", from);

            // 预创建 .part 文件(空)
            using (File.Create(store.TempPathOf(item.Id))) { }

            await hub.BroadcastAsync(new { type = "file.created", data = item });
            return Results.Json(item);
        });

        // 上传分块(顺序追加。offset 用于校验断点续传)
        app.MapPut("/api/files/{id}/chunk", async (string id, HttpContext ctx, FileStore store, WsHub hub) =>
        {
            var item = store.Get(id);
            if (item is null) return Results.NotFound();
            if (item.Status != "uploading") return Results.BadRequest(new { error = "not uploading" });

            long offset = 0;
            if (long.TryParse(ctx.Request.Query["offset"], out var o)) offset = o;

            var tmp = store.TempPathOf(id);
            await using var fs = new FileStream(tmp, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
            if (offset != fs.Length)
                return Results.BadRequest(new { error = "offset mismatch", expected = fs.Length });

            fs.Seek(0, SeekOrigin.End);
            await ctx.Request.Body.CopyToAsync(fs);
            await fs.FlushAsync();

            item.Uploaded = fs.Length;
            await hub.BroadcastAsync(new { type = "file.progress",
                data = new { id, loaded = item.Uploaded, total = item.Size } });

            return Results.Json(new { uploaded = item.Uploaded });
        });

        // 完成上传:.part → 正式文件
        app.MapPost("/api/files/{id}/complete", (string id, FileStore store, WsHub hub) =>
        {
            var item = store.Get(id);
            if (item is null) return Results.NotFound();

            var tmp = store.TempPathOf(id);
            var final = store.PathOf(id);
            try
            {
                if (!File.Exists(tmp)) return Results.BadRequest(new { error = "no upload" });
                var actual = new FileInfo(tmp).Length;
                if (item.Size > 0 && actual != item.Size)
                {
                    store.MarkFailed(id);
                    return Results.BadRequest(new { error = "size mismatch", actual, expected = item.Size });
                }
                if (File.Exists(final)) File.Delete(final);
                File.Move(tmp, final);
                store.MarkDone(id);
                _ = hub.BroadcastAsync(new { type = "file.completed", data = item });
                return Results.Json(item);
            }
            catch (Exception ex)
            {
                store.MarkFailed(id);
                return Results.Problem(ex.Message);
            }
        });

        // 下载(支持 Range)
        app.MapGet("/api/files/{id}", (string id, FileStore store) =>
        {
            var item = store.Get(id);
            if (item is null || item.Status != "done") return Results.NotFound();
            var path = store.PathOf(id);
            if (!File.Exists(path)) return Results.NotFound();
            return Results.File(path, item.MimeType, item.Name, enableRangeProcessing: true);
        });

        // 预览(inline;支持 Range,便于 <video> 拖动)
        app.MapGet("/api/files/{id}/preview", (string id, FileStore store) =>
        {
            var item = store.Get(id);
            if (item is null || item.Status != "done") return Results.NotFound();
            var path = store.PathOf(id);
            if (!File.Exists(path)) return Results.NotFound();
            return Results.File(path, item.MimeType, enableRangeProcessing: true);
        });

        // 删除
        app.MapDelete("/api/files/{id}", async (string id, FileStore store, WsHub hub) =>
        {
            if (!store.Delete(id)) return Results.NotFound();
            await hub.BroadcastAsync(new { type = "file.deleted", data = new { id } });
            return Results.Ok();
        });
    }

    private record InitDto(string? Name, long Size, string? Mime, string? FromDevice);
}
