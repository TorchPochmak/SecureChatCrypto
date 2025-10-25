using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using SecureChat.Common.Models;
using SecureChat.Broker;

namespace SecureChat.Server.Services;

public class RedisConsumerService
{
    private readonly ILogger<RedisConsumerService> _logger;
    private readonly ConnectionMultiplexer _conn;
    private readonly IDatabase _db;

    public RedisConsumerService(ILogger<RedisConsumerService> logger)
    {
        _logger = logger;
        _conn = ConnectionMultiplexer.Connect(RedisConfig.ConnectionString);
        _db = _conn.GetDatabase();
    }

    private string KeyFor(string userId) => $"chat-events-{userId}";

    public async Task<List<ChatMessageEvent>> ConsumeAllAvailableAsync(string userId, TimeSpan timeout, CancellationToken ct)
    {
        var result = new List<ChatMessageEvent>();
        var key = KeyFor(userId);

        if (ct.IsCancellationRequested) return result;

        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            while (!ct.IsCancellationRequested && sw.Elapsed < timeout)
            {
                var val = await _db.ListLeftPopAsync(key).ConfigureAwait(false);
                if (!val.IsNullOrEmpty)
                {
                    try 
                    { 
                        var options = new JsonSerializerOptions
                        {
                            Converters = { new ByteArrayJsonConverter() }
                        };
                        result.Add(JsonSerializer.Deserialize<ChatMessageEvent>(val!, options)!); 
                    }
                    catch (Exception ex) { _logger.LogWarning(ex, "Failed to deserialize chat event for user {User}", userId); }
                    break;
                }

                await Task.Delay(250, ct).ConfigureAwait(false);
            }

            if (result.Count == 0)
            {
                return result;
            }

            while (true)
            {
                var next = await _db.ListLeftPopAsync(key).ConfigureAwait(false);
                if (next.IsNullOrEmpty) break;
                try { result.Add(JsonSerializer.Deserialize<ChatMessageEvent>(next)!); }
                catch (Exception ex) { _logger.LogWarning(ex, "Failed to deserialize chat event for user {User}", userId); }
            }

            if (result.Count > 0)
                _logger.LogInformation("Returned {Count} messages for user {User}", result.Count, userId);

            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error while polling Redis for user {User}", userId);
            return result;
        }
    }
}
