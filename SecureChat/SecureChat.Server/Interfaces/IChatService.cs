using Microsoft.AspNetCore.Mvc;
using SecureChat.Common.Models;
using SecureChat.Common.ViewModels;
using StackExchange.Redis;

namespace SecureChat.Server.Interfaces;

public interface IChatService
{
    Task<Chats?> GetChatByIdAsync(int id);
    Task<Chats> CreateChatAsync(int creatorId, int participantId, string chatName, string algorithm,
        string padding, string modeCipher, string publicKey);
    Task<bool> AcceptChatInvitationAsync(int chatId, int userId, string publicKey);
    Task<bool> RejectChatInvitationAsync(int chatId, int userId);
    Task<bool> LeaveChatAsync(int chatId, int userId);
    Task<IEnumerable<ChatViewModel>> GetUserChatsAsync(int userId);
  
    Task<bool> ChatExists(int idChat);


}