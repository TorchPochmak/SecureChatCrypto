using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SecureChat.Common.Models;

namespace SecureChat.Client.Services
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
            // Resolve current user id for the client before handling the event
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
                            // Initialize chat storage with the full chat info
                            await ChatStorageManager.HandleChatInvitation(
                                currentUserId,
                                chatEvent.ChatId,
                                chatInfo.CreatorId,
                                chatInfo.Name,
                                chatInfo.Algorithm,
                                chatInfo.Padding,
                                chatInfo.ModeCipher
                            );
                            if ((ChatState)chatInfo.State == ChatState.Pending)
                            {
                                await ChatStorageManager.EnableChatResponses(chatEvent.ChatId);
                            }
                        }
                    }
                    break;

                case ChatEventType.Accepted:
                    if (!string.IsNullOrEmpty(chatEvent.Content))
                    {
                        await ChatStorageManager.HandleChatAccepted(
                            currentUserId,
                            chatEvent.ChatId,
                            chatEvent.Content);
                    }
                    break;

                case ChatEventType.ChatDeclined:
                    await ChatStorageManager.HandleChatDeclined(currentUserId, chatEvent.ChatId);
                    break;

                case ChatEventType.ChatLeft:
                    await ChatStorageManager.HandleChatLeft(currentUserId, chatEvent.ChatId);
                    break;

                case ChatEventType.Message:
                    if (!string.IsNullOrEmpty(chatEvent.Content))
                    {
                        await ChatStorageManager.HandleEncryptedMessage(
                            currentUserId,
                            chatEvent.ChatId,
                            chatEvent.SenderId,
                            currentUserId,
                            chatEvent.Content,
                            chatEvent.ContentType,
                            chatEvent.FileName);
                    }
                    break;

                case ChatEventType.Error:
                    break;
            }

            // Notify subscribers that an event was processed (UI can refresh)
            try { ChatEventReceived?.Invoke(this, chatEvent); } catch { }
        }
        
        public void StartLongPolling()
        {
            lock (_lockObject)
            {
                // If there's an existing poll task, stop it first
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
                _pollCancellationTokenSource = null;
            }
        }

        private async Task PollEventsAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    // Make a long poll request and await its completion
                    var hasMessages = await PollEndpointAsync("api/Events/messages", cancellationToken);
                    
                    // After the long poll completes (either with messages or timeout),
                    // wait a small delay before starting the next one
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
                        await Task.Delay(1000, cancellationToken); // Longer delay on error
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
                            // Process and await each event to ensure local storage and UI update
                            await HandleChatEvent(evt);
                        }
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // Log error if needed
            }
            
            return false;
        }
    }
}