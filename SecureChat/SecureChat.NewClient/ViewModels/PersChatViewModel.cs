using Castle.DynamicProxy.Generators;
using Cryptography;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using SecureChat.Common.Models;
using SecureChat.Common.ViewModels;
using SecureChat.NewClient.Crypto;
using SecureChat.NewClient.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Diagnostics;
using SecureChat.Common;

namespace SecureChat.NewClient.ViewModels
{
    public class PersChatViewModel : INotifyPropertyChanged
    {
        private readonly SecureChat.Common.INavigationService _mainWindow;
        private readonly int _chatId;
        private string _algorithm;
        private string _padding;
        private string _mode;
        private DiffieHellmanGenerator? _dh;
        private BigInteger _privateKey;
        private string _sharedSecretBase64 = string.Empty;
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
        private string _goType = "";

        private string _chatAndUserName = string.Empty;
        private string _otherUsername = string.Empty;
        private ContextCrypto? _cryptoCtx;

        public string ChatName { get => _chatAndUserName; set { _chatAndUserName = value; OnPropertyChanged(); } }
        public ObservableCollection<MessageModel> Messages { get => _messages; set { _messages = value; OnPropertyChanged(); } }
        public string NewMessage { get => _newMessage; set { _newMessage = value; OnPropertyChanged(); } }
        public bool IsLoading { get => _isLoading; set { _isLoading = value; OnPropertyChanged(); RaiseAcceptDeclineCanExecuteChanged(); } }
        public bool IsUploading { get => _isUploading; set { _isUploading = value; OnPropertyChanged(); } }
        public string Error { get => _error; set { _error = value; OnPropertyChanged(); } }
        public bool IsDragOver { get => _isDragOver; set { _isDragOver = value; OnPropertyChanged(); } }
        public bool ShowAcceptDecline { get => _showAcceptDecline; set { _showAcceptDecline = value; OnPropertyChanged(); RaiseAcceptDeclineCanExecuteChanged(); } }
        public bool ShowLeave { get => _showLeave; set { _showLeave = value; OnPropertyChanged(); } }
        public bool CanSendMessages { get => _canSendMessages; set { _canSendMessages = value; OnPropertyChanged(); } }

        public string GoType { get => _goType; set { _goType = value; OnPropertyChanged(); } }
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

            SendMessageCommand = new RelayCommand(async _ => await SendMessage(), null);
            UploadFileCommand = new RelayCommand(async _ => await UploadFile(), null);
            LeaveChatCommand = new RelayCommand(async _ =>
            {
                if (IsLoading) IsLoading = false;
                if (IsUploading) IsUploading = false;
                await LeaveChat();
            }, _ => true);
            AcceptInvitationCommand = new RelayCommand(async _ => await AcceptInvitation(), _ => !IsLoading && ShowAcceptDecline);
            DeclineCommand = new RelayCommand(async _ => await DeclineInvitation(), _ => !IsLoading && ShowAcceptDecline);
            MainMenuCommand = new RelayCommand(async _ => { _mainWindow.NavigateBack(); await Task.CompletedTask; }, _ => true);
            ChooseFileCommand = new RelayCommand(async _ => await UploadFile(), null);
            HandleDroppedFilesCommand = new RelayCommand(async obj =>
            {
                if (obj is IEnumerable<string> files)
                {
                    try
                    {
                        foreach (var path in files)
                        {
                            if (new FileInfo(path).Length > 5 * 1024 * 1024)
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
            }, null);

            _ = Initialize();
            DownloadFileCommand = new RelayCommand(async p =>
            {
                _lastDownloadParam = p;
                await DownloadFile();
            }, _ => true);
        }
        public void LoadChatState(ChatState chatState, string? privateKey)
        {

            ShowLeave = chatState == ChatState.Deleted
                || chatState == ChatState.Accepted
                || chatState == ChatState.LeftByOne;

            ShowAcceptDecline = chatState == ChatState.Pending;

            CanSendMessages = chatState == ChatState.Accepted;

            if (chatState == ChatState.Deleted)
            {
                _mainWindow.NavigateBack();
                return;
            }
        }
        private async Task Initialize()
        {
            try
            {
                IsLoading = true;
                Error = string.Empty;

                _isPolling = false;
                await Task.Delay(100);

                var meResp = await HttpClientService.GetAsync("api/Auth/me");
                if (!meResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get user information";
                    return;
                }
                var meJson = await meResp.Content.ReadAsStringAsync();
                var user = JsonSerializer.Deserialize<UserDto>(meJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                _currentUserId = user?.Id ?? 0;
                if(_currentUserId == 0)
                {
                    Error = "User not found. Current Id is 0";
                    return;
                }

                var chatResp = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                var localChatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);

                var chatInfoResp = await HttpClientService.GetAsync($"api/Chat/info/{_chatId}");
                if (!chatInfoResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get chat information";
                    return;
                }

                var chatInfo = JsonSerializer.Deserialize<ChatInfoResponse>(
                    await chatInfoResp.Content.ReadAsStringAsync(),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );
                GoType = "CipherMode: " + (chatInfo?.ModeCipher ?? "") + "\nAlgo: " + (chatInfo?.Algorithm ?? "") + "\nPaddingMode: " + (chatInfo?.Padding ?? "");
                var otherUserResp = await HttpClientService.GetAsync($"api/Auth/users/info/{(chatInfo.CreatorId == _currentUserId ? chatInfo.ParticipantId : chatInfo.CreatorId)}");
                if (!otherUserResp.IsSuccessStatusCode)
                {
                    Error = "Failed to get other user's information";
                    return;
                }

                var otherUser = JsonSerializer.Deserialize<UserDto>(
                    await otherUserResp.Content.ReadAsStringAsync(),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                );

                ChatName = chatResp.ChatName;
                _otherUsername = otherUser.Username;

                LoadChatState((ChatState)chatResp.State, localChatInfo?.PrivateKey);
                await LoadLocalMessages();

                _isPolling = true;
                _ = LongPollLoop();

                try
                {
                    EventService.Instance.ChatEventReceived += async (s, evt) =>
                    {
                        if (evt == null) return;
                        if (evt.ChatId == _chatId)
                        {
                            await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () => await LoadLocalMessages());
                        }
                    };
                }
                catch { }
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
                        pollFailCount = 0;
                        continue;
                    }

                    if (!resp.IsSuccessStatusCode)
                    {
                        pollFailCount++;
                        await Task.Delay(100);
                        continue;
                    }

                    var json = await resp.Content.ReadAsStringAsync();
                    var evt = JsonSerializer.Deserialize<ChatMessageEvent>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (evt == null || evt.ChatId != _chatId) continue;

                    pollFailCount = 0;

                    switch (evt.Type)
                    {
                        case ChatEventType.Message:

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


                    var localChatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                    LoadChatState((ChatState)localChatInfo.State, localChatInfo?.PrivateKey);
                    await LoadLocalMessages();
                }
                catch
                {
                    await Task.Delay(200);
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
                var message = new MessageModel
                {
                    SenderUsername = m.FromId == _currentUserId ? "You" : _otherUsername,
                    ContentType = m.DataType ?? "text",
                    FileName = m.FileName,
                    SentAt = m.SentAt.ToString("o"),
                    IsCurrentUser = m.FromId == _currentUserId
                };

                try
                {
                    if (m.Data != null && m.Data.Length > 0)
                    {
                        if (message.IsImage)
                        {
                            message.ImageData = m.Data;
                        }
                        else if (message.IsText)
                        {
                            message.Content = Converter.GetStringFromBytes(m.Data);
                        }
                        else if (message.IsFile)
                        {
                            message.ImageData = m.Data;
                        }
                    }
                }
                catch { 
                
                }

                Messages.Add(message);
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
                Error = string.Empty;

                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat session key";
                    return;
                }

                var keyBytes = Convert.FromBase64String(chatInfo.PublicKey);
                var cryptoCtx = CryptoService.CreateContext(keyBytes, chatInfo.Algorithm, chatInfo.PaddingMode, chatInfo.CipherMode);
                var encryptedBase64 = cryptoCtx.Encrypt(Converter.GetBytes(NewMessage));

                var response = await HttpClientService.PostAsync($"api/Chat/{_chatId}/send", new SendMessageRequest()
                {
                    Message = encryptedBase64,
                    ContentType = "text",
                    FileName = ""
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

                if (string.IsNullOrWhiteSpace(NewMessage))
                {
                    return;
                }

                await LocalStorageService.SaveMessageAsync(_currentUserId, new MessageRecord
                {
                    FromId = _currentUserId,
                    ToId = chatDb.CreatorId == _currentUserId ? chatDb.ParticipantId : chatDb.CreatorId,
                    ChatId = _chatId,
                    Data = Converter.GetBytes(NewMessage),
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
            try
            {
                var files = await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    var ofd = new Microsoft.Win32.OpenFileDialog()
                    {
                        CheckFileExists = true,
                        Multiselect = false,
                        Filter = "All files (*.*)|*.*"
                    };
                    var res = ofd.ShowDialog();
                    if (res == true) return new[] { ofd.FileName };
                    return Array.Empty<string>();
                });

                if (files != null && files.Length > 0)
                {
                    var path = files[0];
                    if (new FileInfo(path).Length > 5 * 1024 * 1024)
                    {
                        Error = "File size exceeds 5MB limit";
                        return;
                    }
                    await UploadFileFromPath(path);
                }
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
                Error = string.Empty;

                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat session key";
                    return;
                }

                var bytes = await File.ReadAllBytesAsync(path);
                if(string.IsNullOrEmpty(Converter.GetStringFromBytes(bytes)))
                {
                    Error = "Empty file is not allowed";
                    return;
                }
                var keyBytes = Convert.FromBase64String(chatInfo.PublicKey);
                var cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
                var encryptedBase64 = cryptoCtx.Encrypt(bytes);

                string contentType = GetMimeTypeFromExtension(Path.GetExtension(path));
                string fileName = Path.GetFileName(path);
                var response = await HttpClientService.PostAsync($"api/Chat/{_chatId}/send", new SendMessageRequest()
                {
                    Message = encryptedBase64,
                    ContentType = contentType,
                    FileName = fileName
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

                await LocalStorageService.SaveMessageAsync(_currentUserId, new MessageRecord
                {
                    FromId = _currentUserId,
                    ToId = chatDb.CreatorId == _currentUserId ? chatDb.ParticipantId : chatDb.CreatorId,
                    ChatId = _chatId,
                    Data = bytes,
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
                if (string.IsNullOrEmpty(model.FileName) || (model.ImageData == null && string.IsNullOrEmpty(model.Content)))
                {
                    Error = "Invalid file data";
                    return;
                }

                var sfd = new Microsoft.Win32.SaveFileDialog()
                {
                    FileName = model.FileName ?? "file",
                    Filter = "All files (*.*)|*.*"
                };

                var res = sfd.ShowDialog();
                if (res != true) return;

                try
                {
                    model.IsDownloading = true;
                    var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                    if (chatInfo?.PublicKey == null)
                    {
                        Error = "Missing chat session key";
                        return;
                    }

                    byte[] data;
                    if (model.IsText && !string.IsNullOrEmpty(model.Content))
                    {
                        data = Converter.GetBytes(model.Content);
                    }
                    else if (model.ImageData != null)
                    {
                        data = model.ImageData;
                    }
                    else
                    {
                        Error = "No data to save";
                        return;
                    }

                    await File.WriteAllBytesAsync(sfd.FileName, data);

                    try
                    {
                        Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        Error = $"File saved but failed to open: {ex.Message}";
                    }
                }
                finally
                {
                    model.IsDownloading = false;
                }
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
                ".txt" => "plain",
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

        public async Task HandleDhAccept(string bBase64)
        {
            var result = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
            if (result == null)
                return;
            var privateKey = result.PrivateKey;

            var otherPub = Base64ToBigInteger(bBase64);
            var dhTemp = new DiffieHellmanGenerator(DiffieHellmanGenerator.Constants.DefaultPrime, DiffieHellmanGenerator.Constants.DefaultGenerator);
            var priv = Base64ToBigInteger(privateKey);
            var secret = dhTemp.GenerateSessionKey(priv, otherPub);
            _sharedSecretBase64 = BigIntegerToBase64(secret);
            await LocalStorageService.SaveChatInfoAsync(_currentUserId, new ChatInfoRecord
            {
                ChatId = _chatId,
                Algorithm = _algorithm,
                PaddingMode = _padding,
                CipherMode = _mode,
                PrivateKey = privateKey ?? BigIntegerToBase64(_privateKey), 
                PublicKey = BigIntegerToBase64(secret)

            });
            var keyBytes = Convert.FromBase64String(_sharedSecretBase64);
            _cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);
        }

        private async Task LeaveChat()
        {
            try
            {
                IsLoading = true;
                Error = string.Empty;
                _isPolling = false;
                await Task.Delay(100);

                var response = await HttpClientService.GetAsync($"api/Chat/leave/{_chatId}");
                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to leave chat";
                    _isPolling = true;
                    return;
                }

                await LocalStorageService.DeleteChatInfoAsync(_currentUserId, _chatId);
                await LocalStorageService.DeleteMessagesAsync(_currentUserId, _chatId);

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
                Error = string.Empty;

                _isPolling = false;
                await Task.Delay(100);

                var dhGenerator = new DiffieHellmanGenerator(
                    DiffieHellmanGenerator.Constants.DefaultPrime,
                    DiffieHellmanGenerator.Constants.DefaultGenerator
                );
                var privateKey = dhGenerator.GeneratePrivateKey(2048);
                var publicKey = dhGenerator.GeneratePublicKey(privateKey);

                var ourPr = BigIntegerToBase64(privateKey);
                var ourPub = BigIntegerToBase64(publicKey);
                var chatInfo = await LocalStorageService.GetChatInfoAsync(_currentUserId, _chatId);
                if (chatInfo?.PublicKey == null)
                {
                    Error = "Missing chat public key";
                    return;
                }

                var creatorPublicKey = Base64ToBigInteger(chatInfo.PublicKey);
                var sessionKey = dhGenerator.GenerateSessionKey(privateKey, creatorPublicKey);
                var sessionKeyBase64 = BigIntegerToBase64(sessionKey);

                var response = await HttpClientService.PostAsync($"api/Chat/accept/{_chatId}", new AcceptInvitationRequest { PublicKey = ourPub });

                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to accept invitation";
                    return;
                }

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

                ShowAcceptDecline = false;
                ShowLeave = true;
                CanSendMessages = true;

                var keyBytes = Convert.FromBase64String(sessionKeyBase64);
        
                _cryptoCtx = CryptoService.CreateContext(keyBytes, _algorithm, _padding, _mode);

                _isPolling = true;
                _ = LongPollLoop();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                _isPolling = true;
            }
            finally { IsLoading = false; }
        }

        private async Task DeclineInvitation()
        {
            try
            {
                IsLoading = true;
                Error = string.Empty;

                _isPolling = false;
                await Task.Delay(100);

                var response = await HttpClientService.GetAsync($"api/Chat/reject/{_chatId}");
                if (!response.IsSuccessStatusCode)
                {
                    Error = "Failed to decline invitation";
                    return;
                }

                await LocalStorageService.DeleteChatInfoAsync(_currentUserId, _chatId);

                _mainWindow.NavigateBack();
            }
            catch (Exception ex)
            {
                Error = ex.Message;
                _isPolling = true;
            }
            finally { IsLoading = false; }
        }

        private void RaiseAcceptDeclineCanExecuteChanged()
        {
            try
            {
                if (AcceptInvitationCommand is RelayCommand acc) acc.RaiseCanExecuteChanged();
                if (DeclineCommand is RelayCommand dec) dec.RaiseCanExecuteChanged();
            }
            catch { }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class MessageModel : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _isDownloading;
        private byte[] _imageData;
        private string _senderUsername;
        private string _textContent;
        
        public string SenderUsername 
        { 
            get => _senderUsername;
            set
            {
                _senderUsername = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SenderUsername)));
            }
        }
        public string ContentType { get; set; }
        public string FileName { get; set; }
        public string SentAt { get; set; }
        public bool IsCurrentUser { get; set; }
        public string Content 
        { 
            get => _textContent;
            set
            {
                _textContent = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Content)));
            }
        }
        public byte[] ImageData 
        { 
            get => _imageData;
            set 
            { 
                _imageData = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ImageData)));
            }
        }
        public bool IsImage => ContentType != null && (ContentType.Contains("image") || ContentType.EndsWith(".png") || ContentType.EndsWith(".jpg") || ContentType.EndsWith(".jpeg") || ContentType.EndsWith(".gif"));
        public bool IsFile => !string.IsNullOrEmpty(FileName) && !IsImage;
        public bool IsText => string.IsNullOrEmpty(ContentType) || ContentType.StartsWith("text") || ContentType == "text";
        public bool IsDownloading 
        { 
            get => _isDownloading;
            set 
            {
                _isDownloading = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDownloading)));
            }
        }
        public event PropertyChangedEventHandler PropertyChanged;
    }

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
        public event System.EventHandler? CanExecuteChanged;

        public void RaiseCanExecuteChanged()
        {
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
