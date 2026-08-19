namespace LanShare.Models;

public class FileItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public string MimeType { get; set; } = "application/octet-stream";
    public string FromDevice { get; set; } = "";
    public string Status { get; set; } = "uploading"; // uploading | done | failed
    public long CreatedAt { get; set; }
    public long Uploaded { get; set; }
}
