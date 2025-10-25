using System;

namespace SecureChat.Broker
{
    public static class RedisConfig
    {
    public static string ConnectionString { get; } = Environment.GetEnvironmentVariable("REDIS_CONNECTION") ?? "redis:6379";
    }
}
