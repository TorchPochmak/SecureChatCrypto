using SecureChat.Common;
using SecureChat.Common.Models;
using System;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SecureChat.NewClient.Services;

internal class ChatInfoResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int State { get; set; }
    public string Algorithm { get; set; } = "";
    public string Padding { get; set; } = "";
    public string ModeCipher { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int ParticipantId { get; set; }
    public int CreatorId { get; set; }
}

public class ChatEventHandler
{
    private readonly int currentUserId;
    private readonly HttpClientService httpClient;

    public ChatEventHandler(int userId, HttpClientService httpClient)
    {
        currentUserId = userId;
        this.httpClient = httpClient;
    }
    public async Task HandleChatEvent(ChatMessageEvent chatEvent)
    {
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
                            currentUserId,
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
                        currentUserId, 
                        chatEvent.ChatId,
                        Converter.GetStringFromBytes(chatEvent.Content));
                }
                break;

            case ChatEventType.ChatDeclined:
                await ChatStorageManager.HandleChatDeclined(currentUserId, chatEvent.ChatId);
                break;

            case ChatEventType.ChatLeft:
                await ChatStorageManager.HandleChatLeft(currentUserId, chatEvent.ChatId);
                break;

            case ChatEventType.Message:
                if (!string.IsNullOrEmpty(Converter.GetStringFromBytes(chatEvent.Content)))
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
    }
}