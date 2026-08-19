using System.Collections.Concurrent;
using LanShare.Models;

namespace LanShare.Server;

public class TextStore
{
    private readonly ConcurrentDictionary<string, TextMessage> _items = new();

    public IEnumerable<TextMessage> All() =>
        _items.Values.OrderByDescending(t => t.CreatedAt);

    public TextMessage Add(string content, string fromDevice)
    {
        var msg = new TextMessage(
            Guid.NewGuid().ToString("N"),
            content,
            fromDevice,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _items[msg.Id] = msg;
        return msg;
    }

    public bool Delete(string id) => _items.TryRemove(id, out _);
}
