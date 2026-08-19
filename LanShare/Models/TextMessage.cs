namespace LanShare.Models;

public record TextMessage(string Id, string Content, string FromDevice, long CreatedAt);
