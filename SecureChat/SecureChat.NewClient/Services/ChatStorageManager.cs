using SecureChat.Common;
using SecureChat.Common.Models;
using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Reflection.Metadata;
using System.Text.Json;
using System.Threading.Tasks;

namespace SecureChat.NewClient.Services;

public class ChatStorageManager
{
    public static async Task CreateChatFolder(int userId, int chatId)
    {
        var userDir = Path.Combine(AppConstants.ROOT_CLIENT_DATA, userId.ToString());
        if (!Directory.Exists(userDir))
        {
            Directory.CreateDirectory(userDir);
        }
        var downloadPath = Path.Combine(userDir, "downloads");
        if(!Directory.Exists(downloadPath))
        {
            Directory.CreateDirectory(downloadPath);
        }
        await LocalStorageService.InitializeChatDatabase(userId, chatId);
    }

    public static async Task HandleChatDeclined(int userId, int chatId)
    {
        await LocalStorageService.UpdateChatStateAsync(userId, chatId, ChatState.LeftByOne);
        await LocalStorageService.SaveMessageAsync(userId, new MessageRecord
        {
            FromId = userId,
            ToId = userId,
            ChatId = chatId,
            Data = Converter.GetBytes("SYSTEM: Second user declined your invitation"),
            DataType = "text",
            FileName = "",
            SentAt = DateTime.UtcNow
        });
    }

    public static async Task HandleChatLeft(int userId, int chatId)
    {
        await LocalStorageService.UpdateChatStateAsync(userId, chatId, ChatState.LeftByOne);
        await LocalStorageService.SaveMessageAsync(userId, new MessageRecord
        {
            FromId = userId,
            ToId = userId,
            ChatId = chatId,
            Data = Converter.GetBytes("SYSTEM: Second user left the chat."),
            DataType = "text",
            FileName = "",
            SentAt = DateTime.UtcNow
        });
    }

    public static async Task HandleChatInvitation(int userId, int chatId, int creatorId, string chatName, 
        string algorithm, string padding, string modeCipher, string publicKey)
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
            PrivateKey = "",
            PublicKey = publicKey
        });
        await LocalStorageService.SaveMessageAsync(userId, new MessageRecord
        {
            FromId = userId,
            ToId = userId,
            ChatId = chatId,
            Data = Converter.GetBytes("SYSTEM: You've been invited to this chat."),
            DataType = "text",
            FileName = "",
            SentAt = DateTime.UtcNow
        });

    }

    public static async Task HandleChatAccepted(int userId, int chatId, string publicKey)
    {
        await LocalStorageService.UpdateChatStateAsync(userId, chatId, ChatState.Accepted);
        await LocalStorageService.SaveMessageAsync(userId, new MessageRecord
        {
            FromId = userId,
            ToId = userId,
            ChatId = chatId,
            Data = Converter.GetBytes("SYSTEM: Second user accepted your invitation. Try texting!"),
            DataType = "text",
            FileName = "",
            SentAt = DateTime.UtcNow
        });
        await LocalStorageService.SavePublicKeyAsync(userId, chatId, publicKey);
    }

    public static async Task HandleEncryptedMessage(int userId, int chatId, int fromId, int toId, 
        byte[] content, string dataType, string fileName)
    {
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