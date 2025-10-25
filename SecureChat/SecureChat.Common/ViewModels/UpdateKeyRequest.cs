namespace SecureChat.Common.ViewModels
{
    public class DhInviteRequest
    {
        public string P { get; set; }
        public string G { get; set; }
        public string A { get; set; }
    }

    public class UpdateKeyRequest
    {
        public string PublicKey { get; set; }
    }
}