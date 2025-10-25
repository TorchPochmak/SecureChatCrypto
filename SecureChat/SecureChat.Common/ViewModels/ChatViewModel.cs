using SecureChat.Common.Models;

namespace SecureChat.Common.ViewModels;

public class ChatViewModel
{
    public int ChatId { get; set; }
    public User OtherUser { get; set; }
    public ChatState State { get; set; }
}