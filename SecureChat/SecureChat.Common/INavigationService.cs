namespace SecureChat.Common
{
    public interface INavigationService
    {
        void ShowRegister();
        void ShowChats();
        void ShowPersChat(int chatId, string algorithm, string padding, string mode);
        void ShowLogin();
        void NavigateBack();
    }
}
