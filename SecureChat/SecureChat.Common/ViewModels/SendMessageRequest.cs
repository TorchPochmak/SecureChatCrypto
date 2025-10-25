namespace SecureChat.Common.ViewModels;

public class SendMessageRequest
{
    public byte[] Message { get; set; }
    
    public string? ContentType { get; set; }
    public string? FileName { get; set; }
}

public class AcceptInvitationRequest
{
    public string PublicKey { get; set; }
}