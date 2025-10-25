using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using SecureChat.Client.Services;

namespace SecureChat.Client.ViewModels
{
    public class RegisterViewModel : INotifyPropertyChanged
    {
        private string _email = string.Empty;
        private string _password = string.Empty;
        private string _username = string.Empty;
        private string _error = string.Empty;
        private bool _isLoading;
    private readonly SecureChat.Common.INavigationService? _mainWindow;

        public string Email { get => _email; set { _email = value; OnPropertyChanged(); } }
        public string Password { get => _password; set { _password = value; OnPropertyChanged(); } }
        public string Username { get => _username; set { _username = value; OnPropertyChanged(); } }
        public string Error { get => _error; set { _error = value; OnPropertyChanged(); } }
        public bool IsLoading { get => _isLoading; set { _isLoading = value; OnPropertyChanged(); } }

        public ICommand RegisterCommand { get; }

        public RegisterViewModel(SecureChat.Common.INavigationService? mainWindow = null)
        {
            _mainWindow = mainWindow;
            RegisterCommand = new RelayCommand(async _ => await Register(), _ => !IsLoading);
        }

        private async Task Register()
        {
            Error = string.Empty;
            if (!Email.Contains("@")) { Error = "Invalid email"; return; }
            if (Password == null || Password.Length < 6) { Error = "Password must be at least 6 characters"; return; }
            if (Username == null || Username.Length < 3) { Error = "Username must be at least 3 characters"; return; }
            IsLoading = true;
            try
            {
                var response = await HttpClientService.PostAsync("api/Auth/register", new { email = Email, password = Password, username = Username });
                var result = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    Error = result + " " + ((int)response.StatusCode) + " " + (response.ReasonPhrase ?? "");
                    return;
                }
                // Navigate to Login page after successful registration
                _mainWindow?.ShowLogin();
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
