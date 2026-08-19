using System.Collections.Concurrent;
using System.IO;
using LanShare.Models;

namespace LanShare.Server;

public class FileStore
{
    private readonly ConcurrentDictionary<string, FileItem> _items = new();
    public string RootDir { get; }

    public FileStore()
    {
        RootDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LanShare", "files");
        Directory.CreateDirectory(RootDir);
    }

    public string PathOf(string id) => Path.Combine(RootDir, id);
    public string TempPathOf(string id) => Path.Combine(RootDir, id + ".part");

    public IEnumerable<FileItem> All() =>
        _items.Values.OrderByDescending(f => f.CreatedAt);

    public FileItem? Get(string id) => _items.TryGetValue(id, out var f) ? f : null;

    public FileItem Create(string name, long size, string mime, string fromDevice)
    {
        var item = new FileItem
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Size = size,
            MimeType = string.IsNullOrWhiteSpace(mime) ? GuessMime(name) : mime,
            FromDevice = fromDevice,
            Status = "uploading",
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Uploaded = 0
        };
        _items[item.Id] = item;
        return item;
    }

    public bool Delete(string id)
    {
        if (!_items.TryRemove(id, out _)) return false;
        SafeDelete(PathOf(id));
        SafeDelete(TempPathOf(id));
        return true;
    }

    public void MarkDone(string id)
    {
        if (_items.TryGetValue(id, out var f))
        {
            f.Status = "done";
            f.Uploaded = f.Size;
        }
    }

    public void MarkFailed(string id)
    {
        if (_items.TryGetValue(id, out var f)) f.Status = "failed";
    }

    private static void SafeDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public static string GuessMime(string name)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        return ext switch
        {
            ".png"  => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif"  => "image/gif",
            ".webp" => "image/webp",
            ".bmp"  => "image/bmp",
            ".svg"  => "image/svg+xml",
            ".mp4"  => "video/mp4",
            ".webm" => "video/webm",
            ".mov"  => "video/quicktime",
            ".mp3"  => "audio/mpeg",
            ".wav"  => "audio/wav",
            ".ogg"  => "audio/ogg",
            ".pdf"  => "application/pdf",
            ".txt" or ".log" or ".md" => "text/plain",
            ".json" => "application/json",
            ".xml"  => "application/xml",
            ".html" or ".htm" => "text/html",
            ".csv"  => "text/csv",
            ".zip"  => "application/zip",
            _ => "application/octet-stream"
        };
    }
}
