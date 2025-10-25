using SecureChat.Client.ViewModels;

namespace SecureChat.Client.Views
{
    public partial class RegisterView : UserControl
    {
        public RegisterView()
        {
            InitializeComponent();
            DataContext = new RegisterViewModel();
        }

        private void LoginHyperlink_Click(object? sender, RoutedEventArgs e)
        {
            // Find MainWindow and call ShowLogin
            if (VisualRoot is Window window && window.DataContext is MainWindowViewModel vm)
            {
                vm.ShowLogin();
            }
        }
    }
}
