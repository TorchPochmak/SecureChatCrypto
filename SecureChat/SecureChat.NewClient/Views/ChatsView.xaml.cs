using System.Windows.Controls;

namespace SecureChat.NewClient.Views
{
    public partial class ChatsView : UserControl
    {
        public ChatsView()
        {
            InitializeComponent();
        }

        private async void OnUserCreateClick(object sender, System.Windows.RoutedEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button btn) return;
            if (btn.Tag == null) return;
            if (!int.TryParse(btn.Tag.ToString(), out var participantId)) return;

            var dlg = new NewChatDialog { Owner = System.Windows.Application.Current.MainWindow };
            var result = dlg.ShowDialog();
            if (result == true)
            {
                if (DataContext is SecureChat.NewClient.ViewModels.ChatsViewModel vm)
                {
                    vm.NewChatName = dlg.ChatName;
                    await vm.CreateChat(participantId);
                }
            }
        }
    }
}
