using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SecureChat.Common;
using SecureChat.Common.Models;

namespace SecureChat.NewClient.Services
{
    public class EventService
    {
        private static EventService _instance;
        private CancellationTokenSource _pollCancellationTokenSource;
        private Task _pollTask; 
        private readonly object _lockObject = new();
    public event EventHandler<ChatMessageEvent>? ChatEventReceived;

        public static EventService Instance => _instance ??= new EventService();



        public async Task HandleChatEvent(ChatMessageEvent chatEvent)
        {
            var meResp = await HttpClientService.GetAsync("api/Auth/me");
            if (!meResp.IsSuccessStatusCode) return;
            var meJson = await meResp.Content.ReadAsStringAsync();
            var me = JsonSerializer.Deserialize<UserDto>(meJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            var currentUserId = me?.Id ?? 0;

            switch (chatEvent.Type)
            {
                case ChatEventType.ChatInvite:
                    var response = await HttpClientService.GetAsync($"api/Chat/info/{chatEvent.ChatId}");
                    if (response.IsSuccessStatusCode)
                    {
                        var json = await response.Content.ReadAsStringAsync();
                        var chatInfo = JsonSerializer.Deserialize<ChatInfoResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        if (chatInfo != null)
                        {
                            await ChatStorageManager.HandleChatInvitation(
                                me.Id,
                                chatEvent.ChatId,
                                chatInfo.CreatorId,
                                chatInfo.Name,
                                chatInfo.Algorithm,
                                chatInfo.Padding,
                                chatInfo.ModeCipher,
                                Converter.GetStringFromBytes(chatEvent.Content)
                            );
                        }
                    }
                    break;

                case ChatEventType.Accepted:
                    if (!string.IsNullOrEmpty(Converter.GetStringFromBytes(chatEvent.Content)))
                    {
                        await ChatStorageManager.HandleChatAccepted(
                            me.Id,
                            chatEvent.ChatId,
                            Converter.GetStringFromBytes(chatEvent.Content));
                    }
                    break;

                case ChatEventType.ChatDeclined:
                    await ChatStorageManager.HandleChatDeclined(me.Id, chatEvent.ChatId);
                    break;

                case ChatEventType.ChatLeft:
                    await ChatStorageManager.HandleChatLeft(me.Id, chatEvent.ChatId);
                    break;

                case ChatEventType.Message:
                    var chatInf = await LocalStorageService.GetChatInfoAsync(currentUserId, chatEvent.ChatId);
                    if (chatInf?.PublicKey != null
                        && !string.IsNullOrEmpty(Converter.GetStringFromBytes(chatEvent.Content))
                        && chatInf.State == ChatState.Accepted)
                    {
                        var keyBytes = Convert.FromBase64String(chatInf.PublicKey);
                        var cryptoCtx = CryptoService.CreateContext(keyBytes, chatInf.Algorithm, chatInf.PaddingMode, chatInf.CipherMode);
                        var decryptedContent = cryptoCtx.Decrypt(chatEvent.Content);

                        if(!string.IsNullOrWhiteSpace(chatEvent.FileName))
                        {
                            chatEvent.ContentType = GetMimeTypeFromExtension(Path.GetExtension(chatEvent.FileName));
                        }
                        await LocalStorageService.SaveMessageAsync(currentUserId, new MessageRecord
                        {
                            FromId = chatEvent.SenderId,
                            ToId = currentUserId,
                            ChatId = chatEvent.ChatId,
                            Data = decryptedContent,
                            DataType = chatEvent.ContentType,
                            FileName = chatEvent.FileName,
                            SentAt = chatEvent.SentAt
                        });
                    }
                    break;

                case ChatEventType.Error:
                    break;
            }
        }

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

        public void StartLongPolling()
        {
            lock (_lockObject)
            {
                StopLongPolling();
                
                _pollCancellationTokenSource = new CancellationTokenSource();
                _pollTask = PollEventsAsync(_pollCancellationTokenSource.Token);
            }
        }

        public void StopLongPolling()
        {
            lock (_lockObject)
            {
                _pollCancellationTokenSource?.Cancel();
            }
        }

        private async Task PollEventsAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var hasMessages = await PollEndpointAsync("api/Events/messages", cancellationToken);
                    
                    await Task.Delay(100, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception)
                {
                    try
                    {
                        await Task.Delay(100, cancellationToken); 
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
        }

        private async Task<bool> PollEndpointAsync(string endpoint, CancellationToken cancellationToken)
        {
            try
            {
                var response = await HttpClientService.GetAsync(endpoint);
                if (response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NoContent)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var events = JsonSerializer.Deserialize<ChatMessageEvent[]>(json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (events?.Length > 0)
                    {
                        foreach (var evt in events)
                        {
                            await HandleChatEvent(evt).ConfigureAwait(false);
                            try { ChatEventReceived?.Invoke(this, evt); } catch { }
                        }
                        return true;
                    }
                }
            }
            catch (Exception)
            {
              
            }
            
            return false;
        }
    }
}