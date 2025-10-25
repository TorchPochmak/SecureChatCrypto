using SecureChat.Common.Models;
using SecureChat.Common.ViewModels;
using SecureChat.NewClient.Crypto;
using SecureChat.NewClient.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SecureChat.NewClient.ViewModels
{
    public class ChatsViewModel : INotifyPropertyChanged
    {
        private string _searchQuery = string.Empty;
        private ObservableCollection<UserDto> _users = new();
        private ObservableCollection<ChatModel> _chats = new();
        private UserDto? _currentUser;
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
        public ObservableCollection<UserDto> Users { get => _users; set { _users = value; OnPropertyChanged(); } }
        public ObservableCollection<ChatModel> Chats { get => _chats; set { _chats = value; OnPropertyChanged(); } }
        public UserDto? CurrentUser { get => _currentUser; set { _currentUser = value; OnPropertyChanged(); } }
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

        public ChatsViewModel(SecureChat.Common.INavigationService? mainWindow = null)
        {
            _mainWindow = mainWindow;
            Algorithm = Algorithms[0];
            Padding = Paddings[0];
            Mode = Modes[0];
            SearchCommand = new RelayCommand(async _ => await SearchUsers(), _ => !IsLoading);
            CreateChatCommand = new RelayCommand(async id => await CreateChat((int)id), _ => !CreatingChat);
            LoadChatsCommand = new RelayCommand(async _ => await LoadChats(), _ => !IsLoading);
            OpenChatCommand = new RelayCommand(async id => await OpenChat((int)id), _ => true);
            LogoutCommand = new RelayCommand(async _ => await Logout(), _ => true);
            EventService.Instance.ChatEventReceived += OnChatEventReceived;
            _ = Initialize();

            try
            {
                EventService.Instance.ChatEventReceived += async (s, evt) =>
                {
                    if (evt == null) return;
                    if (evt.Type == ChatEventType.ChatInvite || evt.Type == ChatEventType.Accepted || evt.Type == ChatEventType.ChatDeclined || evt.Type == ChatEventType.Cancelled)
                    {
                        await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () => await LoadChats());
                    }
                };
            }
            catch { }
        }
        private void OnChatEventReceived(object? sender, ChatMessageEvent e)
        {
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
                    var user = JsonSerializer.Deserialize<UserDto>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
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
                Users = new ObservableCollection<UserDto>();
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
                    var users = JsonSerializer.Deserialize<List<UserDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    Users = new ObservableCollection<UserDto>(users ?? new List<UserDto>());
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

        private static string BigIntegerToBase64(BigInteger value)
        {
            var bytes = value.ToByteArray(isUnsigned: true, isBigEndian: true);
            return Convert.ToBase64String(bytes);
        }
        private static BigInteger Base64ToBigInteger(string base64)
        {
            var bytes = Convert.FromBase64String(base64);
            return new BigInteger(bytes, isUnsigned: true, isBigEndian: true);
        }
        public async Task CreateChat(int participantId)
        {
            if (CreatingChat) return;
            if (string.IsNullOrWhiteSpace(NewChatName)) return;

            CreatingChat = true;
            Error = string.Empty;
            try
            {
                var dhGenerator = new DiffieHellmanGenerator(
                    DiffieHellmanGenerator.Constants.DefaultPrime,
                    DiffieHellmanGenerator.Constants.DefaultGenerator
                );

                var privateKey = dhGenerator.GeneratePrivateKey(2048);
                var publicKey = dhGenerator.GeneratePublicKey(privateKey);
                string s = BigIntegerToBase64(privateKey);
                string pubs = BigIntegerToBase64(publicKey);
                var response = await HttpClientService.PostAsync("api/Chat/create", new CreateChatRequest()
                {
                    ParticipantId = participantId,
                    ChatName = NewChatName,
                    Algorithm = Algorithm,
                    Padding = Padding,
                    ModeCipher = Mode,
                    PublicKey = BigIntegerToBase64(publicKey)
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

                await Services.LocalStorageService.SaveChatInfoAsync(CurrentUser.Id, new ChatInfoRecord
                {
                    ChatId = res.ChatId,
                    Algorithm = Algorithm,
                    PaddingMode = Padding,
                    CipherMode = Mode,
                    PrivateKey = BigIntegerToBase64(privateKey),
                    PublicKey = BigIntegerToBase64(publicKey),
                    ChatName = NewChatName,
                    CreatorId = _currentUser?.Id ?? 0,
                    State = ChatState.Created
                });

                await LoadChats();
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

                var response = await HttpClientService.GetAsync("api/Chat/userschats");
                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to load chats from server.";
                    return;
                }

                var json = await response.Content.ReadAsStringAsync();
                var serverChats = JsonSerializer.Deserialize<List<ChatModel>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<ChatModel>();

                var dbPath = Path.Combine(AppConstants.ROOT_CLIENT_DATA, CurrentUser.Id.ToString(), "chatsinfo.db");
                
                var localNames = new Dictionary<int, string>();
                HashSet<int> chatsToShow = new HashSet<int>();
                if (File.Exists(dbPath))
                {
                    var connection = await DbConnectionPool.Instance.GetConnectionAsync(dbPath);
                    try
                    {
                        var cmd = connection.CreateCommand();
                        cmd.CommandText = @"SELECT chat_id, chat_name, state FROM ChatInfo";
                        await using var reader = await cmd.ExecuteReaderAsync();
                        var toRemoveIds = new List<int>();
                        while (await reader.ReadAsync())
                        {
                            try
                            {
                                var chatId = reader.GetInt32(0);
                                var chatName = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                                var state = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);

                                if (state == (int)ChatState.Deleted)
                                {
                                    var chatDbPath = Path.Combine(AppConstants.ROOT_CLIENT_DATA, CurrentUser.Id.ToString(), $"chat_{chatId}.db");
                                    try
                                    {
                                        if (File.Exists(chatDbPath))
                                        {
                                            File.Delete(chatDbPath);
                                        }
                                        toRemoveIds.Add(chatId);
                                    }
                                    catch
                                    { 
                                    }
                                    continue;
                                }
                                else
                                {
                                    chatsToShow.Add(chatId);
                                }
                                if (!string.IsNullOrWhiteSpace(chatName)) localNames[chatId] = chatName;
                            }
                            catch { }
                        }

                        if (toRemoveIds.Count > 0)
                        {
                            try
                            {
                                var delCmd = connection.CreateCommand();
                                delCmd.CommandText = $"DELETE FROM ChatInfo WHERE chat_id IN ({string.Join(',', toRemoveIds)})";
                                await delCmd.ExecuteNonQueryAsync();
                            }
                            catch { //Э.
                            }
                        }
                    }
                    finally { await DbConnectionPool.Instance.ReleaseConnectionAsync(dbPath, connection); }
                }

                foreach (var chat in serverChats)
                {
                    if (localNames.TryGetValue(chat.Id, out var localName) && !string.IsNullOrWhiteSpace(localName))
                    {
                        chat.Name = localName + " | with " + chat.Name;
                    }
                }
                serverChats = serverChats.Where(x => chatsToShow.Contains(x.Id)).ToList();
                Chats = new ObservableCollection<ChatModel>(serverChats);
            }
            catch (Exception ex) { Error = ex.Message; }
            finally { IsLoading = false; }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }


    public class ChatModel 
    { 
        public int Id { get; set; } 
        public required string Name { get; set; } 
        public string LastMessage { get; set; } = string.Empty; 
        public string LastMessageTime { get; set; } = string.Empty; 
        public ChatState State { get; set; } 
        public bool CanSendMessages => State == ChatState.Accepted; 
        public bool ShowAcceptDecline => State == ChatState.Pending; 
        public bool ShowLeave => State != ChatState.Deleted; 
    }

    public class CreateChatResult { public int ChatId { get; set; } }
}
