using SecureChat.Client.Services;
using SecureChat.Common.Models;
using SecureChat.Common.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SecureChat.Client.ViewModels
{
    public class ChatsViewModel : INotifyPropertyChanged
    {
        private string _searchQuery = string.Empty;
        private ObservableCollection<UserModel> _users = new();
        private ObservableCollection<ChatModel> _chats = new();
        private UserModel? _currentUser;
        private string _error = string.Empty;
        private bool _isLoading;
        private bool _creatingChat;
        private string _algorithm = string.Empty;
        private string _padding = string.Empty;
        private string _mode = string.Empty;
    private readonly SecureChat.Common.INavigationService? _mainWindow;

        public List<string> Algorithms { get; } = new() { "RC5", "Serpent" };
        public List<string> Paddings { get; } = new() { "PKCS7", "Zeros", "ANSIX923", "ISO10126" };
        public List<string> Modes { get; } = new() { "CBC", "CFB", "ECB", "OFB", "CTR", "PCBC", "RD" };

        public string Algorithm { get => _algorithm; set { _algorithm = value; OnPropertyChanged(); } }
        public string Padding { get => _padding; set { _padding = value; OnPropertyChanged(); } }
        public string Mode { get => _mode; set { _mode = value; OnPropertyChanged(); } }
        public string SearchQuery { get => _searchQuery; set { _searchQuery = value; OnPropertyChanged(); SearchUsersDebounced(); } }
        public ObservableCollection<UserModel> Users { get => _users; set { _users = value; OnPropertyChanged(); } }
        public ObservableCollection<ChatModel> Chats { get => _chats; set { _chats = value; OnPropertyChanged(); } }
        public UserModel? CurrentUser { get => _currentUser; set { _currentUser = value; OnPropertyChanged(); } }
        public string Error { get => _error; set { _error = value; OnPropertyChanged(); } }
        public bool IsLoading { get => _isLoading; set { _isLoading = value; OnPropertyChanged(); } }
        public bool CreatingChat { get => _creatingChat; set { _creatingChat = value; OnPropertyChanged(); } }

        public ICommand SearchCommand { get; }
        public ICommand CreateChatCommand { get; }
        public ICommand DeleteChatCommand { get; }
        public ICommand LoadChatsCommand { get; }
        public ICommand OpenChatCommand { get; }
        public ICommand LogoutCommand { get; }

    private System.Timers.Timer? _searchDebounceTimer;

        public ChatsViewModel(MainWindowViewModel? mainWindow = null)
        {
            _mainWindow = mainWindow;
            Algorithm = Algorithms[0];
            Padding = Paddings[0];
            Mode = Modes[0];
            SearchCommand = new RelayCommand(async _ => await SearchUsers(), _ => !IsLoading);
            CreateChatCommand = new RelayCommand(async id => await CreateChat((int)id), _ => !CreatingChat);
            DeleteChatCommand = new RelayCommand(async id => await DeleteChat((int)id), _ => !IsLoading);
            LoadChatsCommand = new RelayCommand(async _ => await LoadChats(), _ => !IsLoading);
            OpenChatCommand = new RelayCommand(async id => await OpenChat((int)id), _ => true);
            LogoutCommand = new RelayCommand(async _ => await Logout(), _ => true);
            EventService.Instance.ChatEventReceived += OnChatEventReceived;
            _ = Initialize();
        }

        private void OnChatEventReceived(object? sender, ChatMessageEvent e)
        {
            // If the event could affect the chats list (invite, accepted, declined, left), reload
            if (e.Type == ChatEventType.ChatInvite || e.Type == ChatEventType.Accepted || e.Type == ChatEventType.ChatDeclined || e.Type == ChatEventType.ChatLeft)
            {
                _ = LoadChats();
            }
        }

        private async Task Initialize()
        {
            await LoadCurrentUser();
            await LoadChats();
        }

        private async Task LoadCurrentUser()
        {
            try
            {
                IsLoading = true;
                var response = await HttpClientService.GetAsync("api/Auth/me");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var user = JsonSerializer.Deserialize<UserModel>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    CurrentUser = user;
                }
                else
                {
                    Error = "Failed to load user.";
                }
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

        private async Task Logout()
        {
            try
            {
                var response = await HttpClientService.PostAsync("api/Auth/logout", new { });
                // ignore response body; navigate to login regardless
                _mainWindow?.ShowLogin();
            }
            catch { _mainWindow?.ShowLogin(); }
        }

        private void SearchUsersDebounced()
        {
            _searchDebounceTimer?.Stop();
            if (_searchDebounceTimer == null)
            {
                _searchDebounceTimer = new System.Timers.Timer(300) { AutoReset = false };
                _searchDebounceTimer.Elapsed += async (s, e) => await SearchUsers();
            }
            _searchDebounceTimer.Start();
        }

        private async Task SearchUsers()
        {
            
            if (string.IsNullOrWhiteSpace(SearchQuery))
            {
                Users = new ObservableCollection<UserModel>();
                return;
            }
            try
            {
                IsLoading = true;
                Error = string.Empty;
                var response = await HttpClientService.GetAsync($"api/Chat/users?search={SearchQuery}");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var users = JsonSerializer.Deserialize<List<UserModel>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    Users = new ObservableCollection<UserModel>(users ?? new List<UserModel>());
                }
                else
                {
                    Error = "Failed to search users.";
                }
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

        private string _newChatName = string.Empty;
        public string NewChatName { get => _newChatName; set { _newChatName = value; OnPropertyChanged(); } }

        private async Task CreateChat(int participantId)
        {
            if (CreatingChat) return;
            
            // Prompt for chat name in a platform-agnostic way (WPF fallback)
            var chatName = await PromptForChatNameAsync();
            if (string.IsNullOrWhiteSpace(chatName)) return;

            NewChatName = chatName;

            CreatingChat = true;
            Error = string.Empty;
            try
            {
                // Generate Diffie-Hellman keys
                var dhGenerator = new Crypto.DiffieHellmanGenerator(
                    Crypto.DiffieHellmanGenerator.Constants.DefaultPrime,
                    Crypto.DiffieHellmanGenerator.Constants.DefaultGenerator
                );

                // Generate private key (2048 bits to match our prime)
                var privateKey = dhGenerator.GeneratePrivateKey(2048);
                var publicKey = dhGenerator.GeneratePublicKey(privateKey);
                // Create the chat
                var response = await HttpClientService.PostAsync("api/Chat/create", new CreateChatRequest()
                {
                    ParticipantId = participantId,
                    ChatName = NewChatName,
                    Algorithm = Algorithm,
                    Padding = Padding,
                    ModeCipher = Mode,
                    PublicKey = publicKey.ToString("X"),
                });

                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to create chat.";
                    return;
                }

                var json = await response.Content.ReadAsStringAsync();
                var res = JsonSerializer.Deserialize<CreateChatResult>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                
                if (res == null || res.ChatId <= 0)
                {
                    Error = "Invalid chat ID received.";
                    return;
                }

                if (CurrentUser == null)
                {
                    Error = "User information not available.";
                    return;
                }


                
                // Store chat info with encryption details
                await Services.LocalStorageService.SaveChatInfoAsync(CurrentUser.Id, new ChatInfoRecord
                {
                    ChatId = res.ChatId,
                    Algorithm = Algorithm,
                    PaddingMode = Padding,
                    CipherMode = Mode,
                    PrivateKey = privateKey.ToString("X"),
                    PublicKey = publicKey.ToString("X"),
                    ChatName = NewChatName
                });

                // Refresh the chats list
                await LoadChats();
                
                // Navigate to the chat
                _mainWindow?.ShowPersChat(res.ChatId, Algorithm, Padding, Mode);
            }
            catch (HttpRequestException ex)
            {
                Error = ex.Message;
            }
            finally
            {
                CreatingChat = false;
            }
        }

        // Simple prompt fallback for platforms without UI dialog available.
        private Task<string> PromptForChatNameAsync()
        {
            // If NewChatName already has a value, use it. Otherwise return an empty string to cancel.
            return Task.FromResult(NewChatName ?? string.Empty);
        }

        private async Task DeleteChat(int chatId)
        {
            try
            {
                if (CurrentUser == null) return;

                IsLoading = true;
                Error = string.Empty;

                // Delete from local storage first
                await Services.LocalStorageService.DeleteChatInfoAsync(CurrentUser.Id, chatId);
                await Services.LocalStorageService.DeleteMessagesAsync(CurrentUser.Id, chatId);

                // Also try to delete from server, but don't fail if it doesn't work
                try
                {
                    await HttpClientService.DeleteAsync($"api/Chat/{chatId}");
                }
                catch
                {
                    // Ignore server-side deletion errors
                }

                await LoadChats();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task OpenChat(int chatId)
        {
            _mainWindow?.ShowPersChat(chatId, Algorithm, Padding, Mode);
            await Task.CompletedTask;
        }

        private async Task LoadChats()
        {
            try
            {
                if (CurrentUser == null) return;

                IsLoading = true;
                Error = string.Empty;

                // Get server-side chats with their current status
                var response = await HttpClientService.GetAsync("api/Chat/userschats");
                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to load chats from server.";
                    return;
                }

                var json = await response.Content.ReadAsStringAsync();
                var serverChats = JsonSerializer.Deserialize<List<ChatModel>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<ChatModel>();

                // Get local chats info for encryption details
                var dbPath = Path.Combine(AppConstants.ROOT_CLIENT_DATA, CurrentUser.Id.ToString(), "chatsinfo.db");
                if (File.Exists(dbPath))
                {
                    var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
                    try
                    {
                        var cmd = connection.CreateCommand();
                        cmd.CommandText = @"SELECT chat_id, chat_name, algorithm, padding_mode, cipher_mode, private_key FROM ChatInfo";
                        
                        
                        var localChats = new List<ChatModel>();
                        await using var reader = await cmd.ExecuteReaderAsync();
                        while (await reader.ReadAsync())
                        {
                            //You should get info via db
                        }

                        Chats = new ObservableCollection<ChatModel>(localChats);
                    }
                    finally
                    {
                        await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection);
                    }
                }

                Chats = new ObservableCollection<ChatModel>(serverChats);
            }
            catch (Exception ex)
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

    public class UserModel 
    { 
        public int Id { get; set; }
        public required string Username { get; set; }
    }

    public class ChatModel 
    { 
        public int Id { get; set; }
        public required string Name { get; set; }
        public string LastMessage { get; set; } = string.Empty;
        public string LastMessageTime { get; set; } = string.Empty;
        public string Avatar { get; set; } = string.Empty;
        public ChatState State { get; set; }
        public bool CanSendMessages => State == ChatState.Accepted;
        public bool ShowAcceptDecline => State == ChatState.Pending;
        public bool ShowLeave => State != ChatState.Deleted;
    }

    public class CreateChatResult 
    { 
        public int ChatId { get; set; }
    }
}
