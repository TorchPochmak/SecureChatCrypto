using SecureChat.Common.Models;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace SecureChat.Client.Services;

public class ChatStorageManager
{
    public static async Task CreateChatFolder(int userId, int chatId)
    {
        var userDir = Path.Combine(AppConstants.ROOT_CLIENT_DATA, userId.ToString());
        Directory.CreateDirectory(userDir);
        var chatDir = Path.Combine(userDir, $"chat_{chatId}");
        Directory.CreateDirectory(chatDir);
        await LocalStorageService.InitializeChatDatabase(userId, chatId);
    }

    public static async Task DeleteChatFolder(int userId, int chatId)
    {
        var userDir = Path.Combine(AppConstants.ROOT_CLIENT_DATA, userId.ToString());
        var chatDir = Path.Combine(userDir, $"chat_{chatId}");
        
        if (Directory.Exists(chatDir))
        {
            await LocalStorageService.DeleteMessagesAsync(userId, chatId);
            Directory.Delete(chatDir, true);
        }
    }

    public static async Task HandleChatDeclined(int userId, int chatId)
    {
        await DeleteChatFolder(userId, chatId);
    }

    public static async Task HandleChatLeft(int userId, int chatId)
    {
        await DeleteChatFolder(userId, chatId);
    }

    public static async Task HandleChatInvitation(int userId, int chatId, int creatorId, string chatName, 
        string algorithm, string padding, string modeCipher)
    {
        await CreateChatFolder(userId, chatId);
        await LocalStorageService.SaveChatInfoAsync(userId, new ChatInfoRecord
        {
            ChatId = chatId,
            CreatorId = creatorId,
            ChatName = chatName,
            State = ChatState.Pending,
            Algorithm = algorithm,
            PaddingMode = padding,
            CipherMode = modeCipher,
            PrivateKey = ""
        });
    }

    public static async Task EnableChatResponses(int chatId)
    {
        // UI update will be handled by the ViewModel through property changes
        // when the chat state changes to Pending
    }

    public static async Task HandleChatAccepted(int userId, int chatId, string publicKey)
    {
        // Store the public key and update chat state
        await LocalStorageService.UpdateChatStateAsync(userId, chatId, ChatState.Accepted);
        await LocalStorageService.SavePublicKeyAsync(userId, chatId, publicKey);
    }

    public static async Task HandleEncryptedMessage(int userId, int chatId, int fromId, int toId, 
        string content, string dataType, string fileName)
    {
        // Store the encrypted message
        await LocalStorageService.SaveMessageAsync(userId, new MessageRecord
        {
            FromId = fromId,
            ToId = toId,
            ChatId = chatId,
            Data = content,
            DataType = dataType,
            FileName = fileName,
            SentAt = DateTime.UtcNow
        });
    }
}