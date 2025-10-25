using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System;
using System.Linq;
using SecureChat.Client.Services;

namespace SecureChat.Client.ViewModels
{
    public class LoginViewModel : INotifyPropertyChanged
    {
    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _error = string.Empty;
        private bool _isLoading;
    private readonly SecureChat.Common.INavigationService? _mainWindow;

        public string Email { get => _email; set { _email = value; OnPropertyChanged(); } }
        public string Password { get => _password; set { _password = value; OnPropertyChanged(); } }
        public string Error { get => _error; set { _error = value; OnPropertyChanged(); } }
        public bool IsLoading { get => _isLoading; set { _isLoading = value; OnPropertyChanged(); } }

        public ICommand LoginCommand { get; }

        public LoginViewModel(SecureChat.Common.INavigationService? mainWindow = null)
        {
            _mainWindow = mainWindow;
            LoginCommand = new RelayCommand(async _ => await Login(), _ => !IsLoading);
        }

        private async Task Login()
        {
            Error = string.Empty;
            if (!Email.Contains("@")) { Error = "Invalid email"; return; }
            if (Password == null || Password.Length < 6) { Error = "Password must be at least 6 characters"; return; }
            IsLoading = true;
            try
            {
                var response = await HttpClientService.PostAsync("api/Auth/login", new { email = Email, password = Password });
                var result = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    if ((int)response.StatusCode == 401)
                        Error = "Wrong email or password";
                    else
                        Error = result + " " + ((int)response.StatusCode) + " " + (response.ReasonPhrase ?? "");
                    return;
                }
                
                // The cookie will be automatically handled by HttpClientHandler
                // Navigate to Chats page after successful login
                _mainWindow?.ShowChats();
            }
            catch (HttpRequestException ex)
            {
                Error = ex.Message;
            }
            finally
            {
                IsLoading = false;
            }
        }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
