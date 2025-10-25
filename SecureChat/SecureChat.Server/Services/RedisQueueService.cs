using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using SecureChat.Common.Models;
using SecureChat.Broker;

namespace SecureChat.Server.Services;

public class RedisQueueService : IDisposable
{
    private readonly ILogger<RedisQueueService> _logger;
    private readonly ConnectionMultiplexer _conn;
    private readonly IDatabase _db;

    public RedisQueueService(ILogger<RedisQueueService> logger)
    {
        _logger = logger;
        _conn = ConnectionMultiplexer.Connect(RedisConfig.ConnectionString);
        _db = _conn.GetDatabase();
    }

    private string KeyFor(string userId) => $"chat-events-{userId}";
    
    public async Task EnqueueChatEventAsync(string userId, ChatMessageEvent chatEvent)
    {
        var options = new JsonSerializerOptions
        {
            Converters = { new ByteArrayJsonConverter() }
        };
        var json = JsonSerializer.Serialize(chatEvent, options);
        await _db.ListRightPushAsync(KeyFor(userId), json).ConfigureAwait(false);
        _logger.LogInformation("Enqueued event for user {UserId}", userId);
    }

    public void Dispose()
    {
        try { _conn?.Dispose(); } catch { }
    }
}
