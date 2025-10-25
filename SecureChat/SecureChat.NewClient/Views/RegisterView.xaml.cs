using System.Windows;
using System.Windows.Controls;
using SecureChat.NewClient.ViewModels;

namespace SecureChat.NewClient.Views
{
    public partial class RegisterView : UserControl
    {
        public RegisterView()
        {
            InitializeComponent();
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (DataContext is RegisterViewModel vm && sender is PasswordBox pb)
                vm.Password = pb.Password;
        }

        private void LoginHyperlink_Click(object sender, RoutedEventArgs e)
        {
            var wnd = Window.GetWindow(this) as MainWindow;
            if (wnd.DataContext is MainWindowViewModel vm)
            {
                vm.ShowLogin();
            }
        }

        private void TextBox_TextChanged()
        {

        }

        private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
        {

        }

        private void TextBox_TextChanged_1(object sender, TextChangedEventArgs e)
        {

        }

        private void SignUp_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is RegisterViewModel vm)
            {
                if (vm.RegisterCommand?.CanExecute(null) == true)
                    vm.RegisterCommand.Execute(null);
            }
        }
    }
}
