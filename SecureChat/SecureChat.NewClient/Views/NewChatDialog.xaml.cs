using System.Windows;

namespace SecureChat.NewClient.Views
{
    public partial class NewChatDialog : Window
    {
        public NewChatDialog()
        {
            InitializeComponent();
            OkBtn.Click += (s, e) => { DialogResult = true; Close(); };
            CancelBtn.Click += (s, e) => { DialogResult = false; Close(); };
        }

        public string ChatName => NameBox.Text ?? string.Empty;
    }
}
