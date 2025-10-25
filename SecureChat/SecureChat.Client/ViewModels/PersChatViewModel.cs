using Cryptography;
using SecureChat.Client.Crypto;
using SecureChat.Client.Services;
using SecureChat.Common.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Numerics;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SecureChat.Client.ViewModels
{
    public class PersChatViewModel : INotifyPropertyChanged
    {
    private readonly SecureChat.Common.INavigationService _mainWindow;
        private readonly int _chatId;
        private string _algorithm;
        private string _padding;
        private string _mode;
        private DiffieHellmanGenerator _dh;
        private BigInteger _privateKey;
        private string _sharedSecretBase64;
        private int _currentUserId;
        private readonly HashSet<string> _seenMessageKeys = new();

    private ObservableCollection<MessageModel> _messages = new();
    private string _newMessage = string.Empty;
    private bool _isLoading;
    private bool _isUploading;
    private string _error = string.Empty;
        private bool _isDragOver;
        private bool _showAcceptDecline;
        private bool _showLeave;
        private bool _canSendMessages;
        private string _chatName;
        private ContextCrypto _cryptoCtx;

        public string ChatName { get => _chatName; set { _chatName = value; OnPropertyChanged(); } }
        public ObservableCollection<MessageModel> Messages { get => _messages; set { _messages = value; OnPropertyChanged(); } }
        public string NewMessage { get => _newMessage; set { _newMessage = value; OnPropertyChanged(); } }
        public bool IsLoading { get => _isLoading; set { _isLoading = value; OnPropertyChanged(); } }
        public bool IsUploading { get => _isUploading; set { _isUploading = value; OnPropertyChanged(); } }
        public string Error { get => _error; set { _error = value; OnPropertyChanged(); } }
        public bool IsDragOver { get => _isDragOver; set { _isDragOver = value; OnPropertyChanged(); } }
        public bool ShowAcceptDecline { get => _showAcceptDecline; set { _showAcceptDecline = value; OnPropertyChanged(); } }
        public bool ShowLeave { get => _showLeave; set { _showLeave = value; OnPropertyChanged(); } }
        public bool CanSendMessages { get => _canSendMessages; set { _canSendMessages = value; OnPropertyChanged(); } }

        public ICommand SendMessageCommand { get; }
        public ICommand UploadFileCommand { get; }
        public ICommand DownloadFileCommand { get; }
        public ICommand LeaveChatCommand { get; }
        public ICommand DeleteChatCommand { get; }
        public ICommand AcceptInvitationCommand { get; }
        public ICommand HandleDroppedFilesCommand { get; }
        public ICommand MainMenuCommand { get; }
        public ICommand DeclineCommand { get; }
        public ICommand ChooseFileCommand { get; }

        public PersChatViewModel(SecureChat.Common.INavigationService mainWindow, int chatId, string algorithm, string padding, string mode)
        {
            _mainWindow = mainWindow;
            _chatId = chatId;
            _algorithm = algorithm;
            _padding = padding;
            _mode = mode;

            SendMessageCommand = new RelayCommand(async _ => await SendMessage(), _ => !IsUploading && !IsLoading && CanSendMessages);
            UploadFileCommand = new RelayCommand(async _ => await UploadFile(), _ => !IsUploading && CanSendMessages);
            LeaveChatCommand = new RelayCommand(async _ => 
            {
                if (IsLoading) IsLoading = false;
                if (IsUploading) IsUploading = false;
                await LeaveChat();
            }, _ => ShowLeave);
            AcceptInvitationCommand = new RelayCommand(async _ => await AcceptInvitation(), _ => !IsLoading && ShowAcceptDecline);
            DeclineCommand = new RelayCommand(async _ => await DeclineInvitation(), _ => !IsLoading && ShowAcceptDecline);
            MainMenuCommand = new RelayCommand(async _ => { _mainWindow.NavigateBack(); await Task.CompletedTask; }, _ => true);
            ChooseFileCommand = new RelayCommand(async _ => await UploadFile(), _ => !IsUploading && CanSendMessages);
            HandleDroppedFilesCommand = new RelayCommand(async obj => 
            {
                if (obj is IEnumerable<string> files)
                {
                    try
                    {
                        foreach (var path in files)
                        {
                            if (new FileInfo(path).Length > 5 * 1024 * 1024) // 5MB limit
                            {
                                Error = "File size exceeds 5MB limit";
                                continue;
                            }
                            await UploadFileFromPath(path);
                        }
                    }
                    catch (Exception ex)
                    {
                        Error = ex.Message;
                    }
                }
            }, _ => !IsUploading && CanSendMessages);

            _ = Initialize();
        }

        private async Task Initialize()
        {
            try
            {
                IsLoading = true;
                Error = null;

                // Stop polling temporarily
                _isPolling = false;
                await Task.Delay(100);

                // Get current user info
                var meResp = await HttpClientService.GetAsync("api/Auth/me");
                if (!meResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get user information";
                    return;
                }
                var meJson = await meResp.Content.ReadAsStringAsync();
                var user = JsonSerializer.Deserialize<UserDto>(meJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                _currentUserId = user?.Id ?? 0;

                // Get chat info from server
                var chatResp = await HttpClientService.GetAsync($"api/Chat/info/{_chatId}");
                if (!chatResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get chat information";
                    return;
                }

                var chatJson = await chatResp.Content.ReadAsStringAsync();
                var chatInfo = JsonSerializer.Deserialize<ChatInfoResponse>(chatJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (chatInfo == null)
                {
                    Error = "Invalid chat data received";
                    return;
                }

                // Get local chat info
                var localChatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                
                ChatName = chatInfo.Name;
                var chatState = (ChatState)chatInfo.State;

                switch (chatState)
                {
                    case ChatState.Pending:
                        if (localChatInfo?.PrivateKey != null && !string.IsNullOrEmpty(localChatInfo.PrivateKey))
                        {
                            // You sent the request and waiting
                            ShowLeave = true;
                            ShowAcceptDecline = false;
                            CanSendMessages = false;
                        }
                        else
                        {
                            // You received the request
                            ShowLeave = false;
                            ShowAcceptDecline = true;
                            CanSendMessages = false;
                        }
                        break;

                    case ChatState.Accepted:
                        ShowLeave = true;
                        ShowAcceptDecline = false;
                        CanSendMessages = true;

                        if (localChatInfo?.PrivateKey != null && !string.IsNullOrEmpty(localChatInfo.PublicKey))
                        {
                            var keyBytes = Convert.FromBase64String(localChatInfo.PublicKey);
                            _cryptoCtx = CryptoService.CreateContext(keyBytes, chatInfo.Algorithm, chatInfo.Padding, chatInfo.ModeCipher);
                        }
                        break;

                    case ChatState.LeftByOne:
                        ShowLeave = true;
                        ShowAcceptDecline = false;
                        CanSendMessages = false;
                        break;

                    case ChatState.Deleted:
                        ShowLeave = false;
                        ShowAcceptDecline = false;
                        CanSendMessages = false;
                        await LocalStorageService.DeleteChatInfoAsync(_currentUserId, _chatId);
                        await LocalStorageService.DeleteMessagesAsync(_currentUserId, _chatId);
                        _mainWindow.NavigateBack();
                        return;
                }

                await LoadLocalMessages();
                
                _isPolling = true;
                EventService.Instance.ChatEventReceived += OnChatEventReceived;
                _ = LongPollLoop();
            }
            catch (Exception ex)
            {
                Error = $"Initialization error: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        private bool _isPolling;
        private async Task LongPollLoop()
        {
            var pollFailCount = 0;
            const int maxPollFailures = 5;

            while (_isPolling)
            {
                if (pollFailCount >= maxPollFailures)
                {
                    Error = "Connection issues detected. Please check your network.";
                    IsLoading = false;
                    break;
                }

                try
                {
                    if (IsLoading)
                    {
                        await Task.Delay(100);
                        continue;
                    }

                    var resp = await HttpClientService.GetAsync("api/Events/messages?timeoutMs=15000");
                    
                    if (resp.StatusCode == System.Net.HttpStatusCode.NoContent)
                    {
                        pollFailCount = 0; // Reset fail count on successful poll
                        continue;
                    }

                    if (!resp.IsSuccessStatusCode)
                    {
                        pollFailCount++;
                        await Task.Delay(1000); // Exponential backoff
                        continue;
                    }

                    var json = await resp.Content.ReadAsStringAsync();
                    var evt = JsonSerializer.Deserialize<ChatMessageEvent>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (evt == null || evt.ChatId != _chatId) continue;

                    pollFailCount = 0;

                    switch (evt.Type)
                    {
                        case ChatEventType.Message:
                            var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                            if (chatInfo?.PublicKey != null && !string.IsNullOrEmpty(evt.Content))
                            {
                                var keyBytes = Convert.FromBase64String(chatInfo.PublicKey);
                                var cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
                                var decryptedContent = await CryptoService.DecryptTextFromBase64(cryptoCtx, evt.Content);

                                await LocalStorageService.SaveMessageAsync(_currentUserId, new MessageRecord
                                {
                                    FromId = evt.SenderId,
                                    ToId = _currentUserId,
                                    ChatId = _chatId,
                                    Data = decryptedContent,
                                    DataType = evt.ContentType,
                                    FileName = evt.FileName,
                                    SentAt = evt.SentAt
                                });
                            }
                            break;

                        case ChatEventType.ChatLeft:
                            ShowLeave = true;
                            CanSendMessages = false;
                            Error = "Other participant left the chat";
                            break;

                        case ChatEventType.Cancelled:
                            _mainWindow.NavigateBack();
                            return;
                    }

                    await LoadLocalMessages();
                }
                catch
                {
                    await Task.Delay(1000);
                }
            }
        }

        private async Task LoadLocalMessages()
        {
            Messages.Clear();
            var list = await LocalStorageService.GetMessagesAsync(_currentUserId, _chatId, 200);
            list.Reverse();
            foreach (var m in list)
            {
                string content = m.Data;
                Messages.Add(new MessageModel
                {
                    SenderUsername = m.FromId == _currentUserId ? "You" : $"User {m.FromId}",
                    Content = content,
                    ContentType = m.DataType ?? "text",
                    FileName = m.FileName,
                    SentAt = m.SentAt.ToString("o"),
                    IsCurrentUser = m.FromId == _currentUserId,
                    EncryptedContent = m.Data
                });
            }
        }

        private void OnChatEventReceived(object? sender, ChatMessageEvent e)
        {
            // If the event belongs to the active chat, refresh messages and state
            if (e.ChatId == _chatId)
            {
                _ = LoadLocalMessages();
            }
        }

        private async Task SendMessage()
        {
            if (string.IsNullOrWhiteSpace(NewMessage)) 
            {
                Error = "Message cannot be empty";
                return;
            }

            try
            {
                IsLoading = true;
                Error = null;

                // Get chat info for session key
                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat session key";
                    return;
                }

                // Encrypt the message
                var keyBytes = Convert.FromBase64String(chatInfo.PublicKey);
                var cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
                string encryptedBase64 = await CryptoService.EncryptTextToBase64(cryptoCtx, NewMessage);

                // Send encrypted message
                var response = await HttpClientService.PostAsync($"api/Chat/{_chatId}/send", new
                {
                    message = encryptedBase64,
                    contentType = "text"
                });

                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to send message";
                    return;
                }

                var chatResp = await HttpClientService.GetAsync($"api/Chat/info/{_chatId}");
                if (!chatResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get chat information";
                    return;
                }

                var chatJson = await chatResp.Content.ReadAsStringAsync();
                var chatDb = JsonSerializer.Deserialize<ChatInfoResponse>(chatJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (chatDb == null)
                {
                    Error = "Invalid chat data received";
                    return;
                }

                // Save to local storage
                await LocalStorageService.SaveMessageAsync(_currentUserId, new MessageRecord
                {
                    FromId = _currentUserId,
                    ToId = chatDb.CreatorId == _currentUserId ? chatDb.ParticipantId : chatDb.CreatorId,
                    ChatId = _chatId,
                    Data = NewMessage,
                    DataType = "text",
                    SentAt = DateTime.UtcNow,
                });

                NewMessage = string.Empty;
                await LoadLocalMessages();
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

        private async Task UploadFile()
        {
            if (_cryptoCtx == null) return;
            try
            {
                var dialog = new Avalonia.Controls.OpenFileDialog
                {
                    AllowMultiple = false
                };
                var paths = await dialog.ShowAsync(App.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime == null ? null : (App.Current.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime).MainWindow);
                if (paths == null || paths.Length == 0) return;
                var path = paths[0];
                await UploadFileFromPath(path);
            }
            catch (Exception ex)
            {
                Error = ex.Message;
            }
        }

        public async Task UploadFileFromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                IsUploading = true;
                Error = null;

                // Get chat info for session key
                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat session key";
                    return;
                }

                // Read and encrypt file
                var bytes = await File.ReadAllBytesAsync(path);
                var keyBytes = Convert.FromBase64String(chatInfo.PublicKey);
                var cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
                string encryptedBase64 = await CryptoService.EncryptBytesToBase64(cryptoCtx, bytes);

                // Prepare and send payload
                string contentType = GetMimeTypeFromExtension(Path.GetExtension(path));
                string fileName = Path.GetFileName(path);
                var response = await HttpClientService.PostAsync($"api/Chat/{_chatId}/send", new
                {
                    message = encryptedBase64,
                    contentType = contentType,
                    fileName = fileName
                });

                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to upload file";
                    return;
                }
                var chatResp = await HttpClientService.GetAsync($"api/Chat/info/{_chatId}");
                if (!chatResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get chat information";
                    return;
                }

                var chatJson = await chatResp.Content.ReadAsStringAsync();
                var chatDb = JsonSerializer.Deserialize<ChatInfoResponse>(chatJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (chatDb == null)
                {
                    Error = "Invalid chat data received";
                    return;
                }

                // Save to local storage
                await LocalStorageService.SaveMessageAsync(_currentUserId, new MessageRecord
                {
                    FromId = _currentUserId,
                    ToId = chatDb.CreatorId == _currentUserId ? chatDb.ParticipantId : chatDb.CreatorId,
                    ChatId = _chatId,
                    Data = encryptedBase64,
                    DataType = contentType,
                    FileName = fileName,
                    SentAt = DateTime.UtcNow
                });

                await LoadLocalMessages();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
            }
            finally
            {
                IsUploading = false;
            }
        }

        private async Task DownloadFile()
        {
            try
            {
                if (_lastDownloadParam is not MessageModel model) return;
                if (string.IsNullOrEmpty(model.FileName) || string.IsNullOrEmpty(model.EncryptedContent)) 
                {
                    Error = "Invalid file data";
                    return;
                }

                // Get chat info for session key
                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat session key";
                    return;
                }

                // Create crypto context and decrypt
                var keyBytes = Convert.FromBase64String(chatInfo.PublicKey);
                var cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
                var data = await CryptoService.DecryptBytesFromBase64(cryptoCtx, model.EncryptedContent);

                // Create downloads directory
                var dir = Path.Combine(AppConstants.ROOT_CLIENT_DATA, _currentUserId.ToString(), "downloads");
                Directory.CreateDirectory(dir);

                // Generate unique filename if file exists
                var fileName = model.FileName;
                var fileNameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
                var extension = Path.GetExtension(fileName);
                var counter = 1;
                var outPath = Path.Combine(dir, fileName);
                
                while (File.Exists(outPath))
                {
                    fileName = $"{fileNameWithoutExt}_{counter}{extension}";
                    outPath = Path.Combine(dir, fileName);
                    counter++;
                }

                // Save file
                await File.WriteAllBytesAsync(outPath, data);
            }
            catch (Exception ex)
            {
                Error = $"Failed to download file: {ex.Message}";
            }
        }

        private object _lastDownloadParam;

        private static string GetMimeTypeFromExtension(string ext)
        {
            ext = (ext ?? string.Empty).ToLowerInvariant();
            return ext switch
            {
                ".png" => "image/png",
                ".jpg" => "image/jpeg",
                ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".pdf" => "application/pdf",
                ".txt" => "text/plain",
                ".mp4" => "video/mp4",
                ".mp3" => "audio/mpeg",
                _ => "application/octet-stream"
            };
        }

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

        //����������, �����, ���� ����� ��� �������� ����-������
        public async Task HandleDhAccept(string bBase64)
        {
            //var storedPrivateKeyBase64 = 
            //var otherPub = Base64ToBigInteger(bBase64);
            //if (_dh == null && !string.IsNullOrEmpty(_storedPrivateKeyBase64))
            //{
            //    var priv = Base64ToBigInteger(_storedPrivateKeyBase64);
            //    var dhTemp = new DiffieHellmanGenerator(DiffieHellmanGenerator.Constants.DefaultPrime, DiffieHellmanGenerator.Constants.DefaultGenerator);
            //    var secret = dhTemp.GenerateSessionKey(priv, otherPub);
            //    _sharedSecretBase64 = BigIntegerToBase64(secret);
            //}
            //else if (_dh != null)
            //{
            //    var secret = _dh.GenerateSessionKey(_privateKey, otherPub);
            //    _sharedSecretBase64 = BigIntegerToBase64(secret);
            //}
            //await LocalStorageService.SaveChatInfoAsync(_currentUserId, new ChatInfoRecord
            //{
            //    ChatId = _chatId,
            //    Algorithm = _algorithm,
            //    PaddingMode = _padding,
            //    CipherMode = _mode,
            //    PrivateKey = _storedPrivateKeyBase64 ?? BigIntegerToBase64(_privateKey)
            //});
            //var keyBytes = Convert.FromBase64String(_sharedSecretBase64);
            //_cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
        }


        private async Task LeaveChat()
        {
            try
            {
                IsLoading = true;
                Error = null;
                _isPolling = false;
                await Task.Delay(100);

                // Leave chat on server
                var response = await HttpClientService.PostAsync($"api/Chat/leave/{_chatId}", new {});
                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to leave chat";
                    _isPolling = true;
                    return;
                }

                // Clean up local data
                await LocalStorageService.DeleteChatInfoAsync(_currentUserId, _chatId);
                await LocalStorageService.DeleteMessagesAsync(_currentUserId, _chatId);

                // Navigate back
                _mainWindow.NavigateBack();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                _isPolling = true;
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task AcceptInvitation()
        {
            try
            {
                IsLoading = true;
                Error = null;

                // Temporarily stop polling while we handle the acceptance
                _isPolling = false;
                await Task.Delay(100);

                // Generate DH keys
                var dhGenerator = new DiffieHellmanGenerator(
                    DiffieHellmanGenerator.Constants.DefaultPrime,
                    DiffieHellmanGenerator.Constants.DefaultGenerator
                );
                var privateKey = dhGenerator.GeneratePrivateKey(2048);
                var publicKey = dhGenerator.GeneratePublicKey(privateKey);
                
                // Get the chat info to get creator's public key
                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat public key";
                    return;
                }

                // Calculate session key
                var creatorPublicKey = Base64ToBigInteger(chatInfo.PublicKey);
                var sessionKey = dhGenerator.GenerateSessionKey(privateKey, creatorPublicKey);
                var sessionKeyBase64 = BigIntegerToBase64(sessionKey);

                // Accept the invitation with our public key
                var response = await HttpClientService.PostAsync($"api/Chat/accept/{_chatId}", new
                {
                    publicKey = BigIntegerToBase64(publicKey)
                });

                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to accept invitation";
                    return;
                }

                // Save our keys and update chat state
                await LocalStorageService.SaveChatInfoAsync(_currentUserId, new ChatInfoRecord
                {
                    ChatId = _chatId,
                    Algorithm = _algorithm,
                    PaddingMode = _padding,
                    CipherMode = _mode,
                    PrivateKey = BigIntegerToBase64(privateKey),
                    PublicKey = sessionKeyBase64,
                    ChatName = ChatName,
                    State = ChatState.Accepted
                });

                // Update UI state
                ShowAcceptDecline = false;
                ShowLeave = true;
                CanSendMessages = true;

                // Initialize crypto context
                var keyBytes = Convert.FromBase64String(sessionKeyBase64);
                _cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);

                // Resume polling
                _isPolling = true;
                _ = LongPollLoop();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                _isPolling = true;
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task DeclineInvitation()
        {
            try
            {
                IsLoading = true;
                Error = null;

                // Temporarily stop polling
                _isPolling = false;
                await Task.Delay(100);

                // Decline the invitation
                var response = await HttpClientService.PostAsync($"api/Chat/reject/{_chatId}", new {});
                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to decline invitation";
                    return;
                }

                // Clean up local data
                await LocalStorageService.DeleteChatInfoAsync(_currentUserId, _chatId);
                await LocalStorageService.DeleteMessagesAsync(_currentUserId, _chatId);

                // Navigate back
                _mainWindow.NavigateBack();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                _isPolling = true;
            }
            finally
            {
                IsLoading = false;
            }
        }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class MessageModel { public string SenderUsername { get; set; } public string Content { get; set; } public string ContentType { get; set; } public string FileName { get; set; } public string SentAt { get; set; } public bool IsCurrentUser { get; set; } public string EncryptedContent { get; set; } }

    public class RelayCommand : System.Windows.Input.ICommand
    {
        private readonly Func<object?, Task> _execute;
        private readonly Predicate<object?>? _canExecute;
        public RelayCommand(Func<object?, Task> execute, Predicate<object?>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }
        public bool CanExecute(object? parameter) => _canExecute == null || _canExecute(parameter);
        public async void Execute(object? parameter) => await _execute(parameter);
        public event System.EventHandler? CanExecuteChanged { add { } remove { } }
    }
}
