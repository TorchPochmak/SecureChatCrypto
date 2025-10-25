using System.Text.Json.Serialization;

namespace SecureChat.Common.Models;

public class ChatMessageEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public int ChatId { get; set; }
    public int SenderId { get; set; }
    public DateTime SentAt { get; set; }
    public ChatEventType Type { get; set; }

    public byte[] Content { get; set; }  
    public string? ChatName { get; set; } 
    
    public string? ContentType { get; set; }  
    public string? FileName { get; set; }   
}