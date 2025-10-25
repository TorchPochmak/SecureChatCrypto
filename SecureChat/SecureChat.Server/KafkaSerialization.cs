using System.Text.Json;
using Confluent.Kafka;

namespace SecureChat.Broker;

public class KafkaSerialization
{
    public class JsonSerializer<T> : ISerializer<T>
    {
        public byte[] Serialize(T data, SerializationContext context)
            => JsonSerializer.SerializeToUtf8Bytes(data);
    }

    public class JsonDeserializer<T> : IDeserializer<T>
    {
        public T Deserialize(ReadOnlySpan<byte> data, bool isNull, SerializationContext context)
        {
            if (isNull || data.IsEmpty)
            {
                return default!;
            }
            try
            {
                var reader = new Utf8JsonReader(data);
                return JsonSerializer.Deserialize<T>(ref reader, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            }
            catch (JsonException e)
            {
                throw new InvalidOperationException($"Unable to deserialize message: {e.Message}", e);
            }
        }
    }
}