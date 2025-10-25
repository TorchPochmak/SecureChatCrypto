using System.Text.Json;
using System.Text.Json.Serialization;

namespace SecureChat.Server.Services;

public class ByteArrayJsonConverter : JsonConverter<byte[]>
{
    public override byte[] Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string base64String = reader.GetString();
            return Convert.FromBase64String(base64String);
        }
        
        throw new JsonException("Expected base64 string for byte array");
    }

    public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
    {
        string base64String = Convert.ToBase64String(value);
        writer.WriteStringValue(base64String);
    }
}