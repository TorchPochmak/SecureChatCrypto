using Avalonia.Controls;
using Avalonia.Interactivity;
using SecureChat.Client.ViewModels;

namespace SecureChat.Client.Views
{
    public partial class LoginView : UserControl
    {
        public LoginView()
        {
            InitializeComponent();
            DataContext = new LoginViewModel();
        }

        private void SignUpHyperlink_Click(object? sender, RoutedEventArgs e)
        {
            // Find MainWindow and call ShowRegister
            if (VisualRoot is Window window && window.DataContext is MainWindowViewModel vm)
            {
                vm.ShowRegister();
            }
        }
    }
}
