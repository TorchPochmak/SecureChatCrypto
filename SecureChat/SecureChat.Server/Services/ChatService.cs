using Microsoft.EntityFrameworkCore;
using SecureChat.Common;
using SecureChat.Common.Models;
using SecureChat.Common.ViewModels;
using SecureChat.Database;
using SecureChat.Server.Interfaces;

namespace SecureChat.Server.Services;

public class ChatService : IChatService
{
    private readonly IDbContextFactory<SecureChatDbContext> dbContext;
    private readonly RedisQueueService _queueService;
    private readonly ILogger<ChatService> _logger;

    public ChatService(IDbContextFactory<SecureChatDbContext> _dbContext, RedisQueueService queueService, ILogger<ChatService> logger)
    {
        dbContext = _dbContext;
        _queueService = queueService;
        _logger = logger;
    }
    public async Task<Chats?> GetChatByIdAsync(int id)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        return await context.Chat
            .Include(c => c.Creator)
            .Include(c => c.Participant)
            .FirstOrDefaultAsync(c => c.Id == id && c.State != ChatState.Deleted);
    }
    
    public async Task<bool> MarkChatForDeletion(int chatId)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        var chat = await context.Chat.FindAsync(chatId);
        
        if (chat == null || chat.State == ChatState.Deleted)
            return false;

        if (chat.State == ChatState.LeftByOne)
        {
            context.Chat.Remove(chat);
        }
        else
        {
            chat.State = ChatState.LeftByOne;
        }
        
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<Chats> CreateChatAsync(int creatorId, int participantId, string chatName, 
        string algorithm, string padding, string modeCipher, string publicKey)
    {
        _logger.LogInformation("Creating new chat with name: {ChatName}", chatName);
        await using var context = await dbContext.CreateDbContextAsync();
        var chat = new Chats
        {
            Algorithm = algorithm,
            Padding = padding,
            ModeCipher = modeCipher,
            Name = chatName,
            State = ChatState.Pending,
            CreatorId = creatorId,
            ParticipantId = participantId,
            CreatedAt = DateTime.UtcNow
        };
        await context.Chat.AddAsync(chat);
        await context.SaveChangesAsync();

        await _queueService.EnqueueChatEventAsync(participantId.ToString(), new ChatMessageEvent
        {
            Type = ChatEventType.ChatInvite,
            ChatId = chat.Id,
            SenderId = creatorId,
            Content = Converter.GetBytes(publicKey),
            ChatName = chatName,
            SentAt = DateTime.UtcNow
        });

        _logger.LogInformation("Chat created successfully with ID: {ChatId}", chat.Id);
        return chat;
    }

    public async Task<bool> AcceptChatInvitationAsync(int chatId, int userId, string publicKey)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        var chat = await context.Chat.FindAsync(chatId);
        
        if (chat == null || chat.ParticipantId != userId || chat.State != ChatState.Pending)
            return false;

        chat.State = ChatState.Accepted;
        await context.SaveChangesAsync();

        await _queueService.EnqueueChatEventAsync(chat.CreatorId.ToString(), new ChatMessageEvent
        {
            Type = ChatEventType.Accepted,
            ChatId = chatId,
            SenderId = userId,
            Content = Converter.GetBytes(publicKey),
            SentAt = DateTime.UtcNow
        });

        return true;
    }

    public async Task<bool> RejectChatInvitationAsync(int chatId, int userId)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        var chat = await context.Chat.FindAsync(chatId);
        
        if (chat == null || chat.ParticipantId != userId || chat.State != ChatState.Pending)
            return false;

        chat.State = ChatState.LeftByOne;

        await _queueService.EnqueueChatEventAsync(chat.CreatorId.ToString(), new ChatMessageEvent
        {
            Type = ChatEventType.ChatDeclined,
            ChatId = chatId,
            SenderId = userId,
            Content = Converter.GetBytes("Chat invitation rejected"),
            SentAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> LeaveChatAsync(int chatId, int userId)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        var chat = await context.Chat
            .FirstOrDefaultAsync(c => c.Id == chatId);

        if (chat == null)
            return false;

        if (chat.State == ChatState.Pending)
        {
            if (chat.CreatorId == userId)
            {
                chat.State = ChatState.LeftByOne;

                await _queueService.EnqueueChatEventAsync(chat.ParticipantId.ToString(), new ChatMessageEvent
                {
                    Type = ChatEventType.Cancelled,
                    ChatId = chatId,
                    SenderId = userId,
                    Content = Converter.GetBytes("Chat invitation was cancelled"),
                    SentAt = DateTime.UtcNow
                });
            }
        }
        else if (chat.State == ChatState.Accepted)
        {
            chat.State = ChatState.LeftByOne;
            await _queueService.EnqueueChatEventAsync(chat.ParticipantId.ToString(), new ChatMessageEvent
            {
                Type = ChatEventType.ChatLeft,
                ChatId = chatId,
                SenderId = userId,
                Content = Converter.GetBytes("Second user left the chat. You can't send any new messages"),
                SentAt = DateTime.UtcNow
            });
        }
        else if(chat.State == ChatState.LeftByOne)
        {
            context.Chat.Remove(chat);
        }
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ChatExists(int idChat)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        return await context.Chat.AnyAsync(u => u.Id == idChat);
    }

    public async Task<IEnumerable<ChatViewModel>> GetUserChatsAsync(int userId)
    {
        await using var context = await dbContext.CreateDbContextAsync();
        var chats = await context.Chat
            .Where(c => (c.CreatorId == userId || c.ParticipantId == userId) && 
                       c.State != ChatState.Deleted)
            .Include(c => c.Creator)
            .Include(c => c.Participant)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        return chats.Select(c => new ChatViewModel
        {
            ChatId = c.Id,
            OtherUser = c.CreatorId == userId ? c.Participant : c.Creator,
            State = c.State
        });
    }

}