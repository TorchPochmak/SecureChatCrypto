using System.Windows;
using System.Windows.Controls;
using SecureChat.NewClient.ViewModels;

namespace SecureChat.NewClient.Views
{
    public partial class LoginView : UserControl
    {
        public LoginView()
        {
            InitializeComponent();
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is LoginViewModel vm && sender is PasswordBox pb)
                vm.Password = pb.Password;
        }

        private void SignUpHyperlink_Click(object sender, RoutedEventArgs e)
        {
            var wnd = Window.GetWindow(this) as MainWindow;
            if (wnd.DataContext is MainWindowViewModel vm)
            {
                vm.ShowRegister();
            }
        }
    }
}
