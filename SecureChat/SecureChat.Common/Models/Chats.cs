namespace SecureChat.Common.Models;

public class Chats
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Algorithm { get; set; }
    public string? Padding { get; set; }
    public string? ModeCipher { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTime.UtcNow;
    public ChatState State { get; set; } = ChatState.Pending;
    public int CreatorId { get; set; }
    public int ParticipantId { get; set; }
    
    public virtual User? Creator { get; set; }
    public virtual User? Participant { get; set; }
}