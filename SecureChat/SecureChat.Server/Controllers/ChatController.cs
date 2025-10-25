using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SecureChat.Common;
using SecureChat.Common.Models;
using SecureChat.Common.ViewModels;
using SecureChat.Database;
using SecureChat.Server.Crypto;
using SecureChat.Server.Interfaces;
using SecureChat.Server.Services;
using SecureChat.Server.Services;
using System;
using System.Numerics;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace SecureChat.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly IChatService _chatService;
    private readonly IDbContextFactory<SecureChatDbContext> _dbContextFactory;
    private readonly ILogger<ChatController> _logger;
    private readonly IUserService _userService;
    private readonly RedisQueueService _queueService;

    public ChatController(
        IChatService chatService,
        IDbContextFactory<SecureChatDbContext> dbContextFactory,
        ILogger<ChatController> logger,
        IUserService userService,
        RedisQueueService queueService)
    {
        _chatService = chatService;
        _dbContextFactory = dbContextFactory;
        _logger = logger;
        _userService = userService;
        _queueService = queueService;

    }


    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] string search)
    {
       _logger.LogInformation($"begain");
        try
        {
            int userId = GetCurrentUserId();
            await using var context = _dbContextFactory.CreateDbContext();
            _logger.LogInformation($"begain1");
            var query = context.Users
                .Where(u => u.Id != userId); 
            if (!string.IsNullOrWhiteSpace(search))
            {
                string lowerSearch = search.ToLower();
                query = query.Where(u => EF.Functions.Like(u.Username.ToLower(), $"%{lowerSearch}%"));
            }
            _logger.LogInformation($"begain12");
            var users = await query
                .OrderBy(u => u.Username)
                .Select(u => new
                {
                    id = u.Id,
                    username = u.Username
                })
                .ToListAsync();
            _logger.LogInformation($"begain123");
            _logger.LogInformation($"Found {users.Count} users for search query: {search}");

            return Ok(users);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message);
            return StatusCode(500, "Internal server error");
        }
    }

    private int GetCurrentUserId()
    {
        _logger.LogInformation($"User.Identity.IsAuthenticated: {User.Identity?.IsAuthenticated}");
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
        {
            _logger.LogError("User ID not found in claims!");
            throw new InvalidOperationException("User ID not found");
        }

        _logger.LogInformation($"User ID from claims: {userIdClaim.Value}");
        return int.Parse(userIdClaim.Value);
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

    [HttpGet("userschats")]
    public async Task<IActionResult> GetAllChatsAsync([FromQuery] string search = null)
    {
        try
        {
            var currentUserId = GetCurrentUserId();
            var chats = await _chatService.GetUserChatsAsync(currentUserId);

            var result = chats
                .Select(c => new UsersChatsModel()
                {
                    Id = c.ChatId,
                    Name = c.OtherUser.Username
                })
                .AsQueryable(); if (!string.IsNullOrWhiteSpace(search))
            {
                result = result.Where(x => EF.Functions.Like(x.Name, $"%{search}%"));
            }

            return Ok(result.ToList());
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Authentication error while getting chats");
            return Unauthorized(new { Message = "Authentication required" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while getting chats");
            return StatusCode(StatusCodes.Status500InternalServerError, new { Message = "An error occurred" });
        }
    }
    [HttpPost("create")]
    public async Task<IActionResult> CreateChat([FromBody] CreateChatRequest request)
    {
        var currentUserId = GetCurrentUserId();
        int participantId = request.ParticipantId;

        await using var context = await _dbContextFactory.CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();

        try
        {
            var participantUser = await _userService.GetUserByIdAsync(participantId);
            if (participantUser == null)
            {
                _logger.LogInformation("[CreateChat] User not found");
                return BadRequest("User not found");
            }

            var chat = await _chatService.CreateChatAsync(
                currentUserId,
                participantId, 
                request.ChatName, 
                request.Algorithm, 
                request.Padding,
                request.ModeCipher,
                request.PublicKey);

            await transaction.CommitAsync();

            return Ok(new { ChatId = chat.Id });
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[CreateChat] error with creating new chat: " + ex.Message);
            await transaction.RollbackAsync();
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("accept/{chatId}")]
    public async Task<IActionResult> AcceptChat(int chatId, [FromBody] AcceptInvitationRequest publicKeyReq)
    {
        var currentUserId = GetCurrentUserId();
        
        if (await _chatService.AcceptChatInvitationAsync(chatId, currentUserId, publicKeyReq.PublicKey))
        {
            return Ok();
        }
        
        return BadRequest("Unable to accept chat invitation");
    }

    [HttpGet("reject/{chatId}")]
    public async Task<IActionResult> RejectChat(int chatId)
    {
        var currentUserId = GetCurrentUserId();
        
        if (await _chatService.RejectChatInvitationAsync(chatId, currentUserId))
        {
            return Ok();
        }
        
        return BadRequest("Unable to reject chat invitation");
    }

    [HttpGet("leave/{chatId}")]
    public async Task<IActionResult> LeaveChat(int chatId)
    {
        var currentUserId = GetCurrentUserId();

        if (await _chatService.LeaveChatAsync(chatId, currentUserId))
        {
            return Ok();
        }

        return BadRequest("Unable to leave chat");
    }

    [HttpPost("{chatId}/send")]
    public async Task<IActionResult> SendMessage(int chatId, [FromBody] SendMessageRequest request)
    {
        await using var context = await _dbContextFactory.CreateDbContextAsync();
        var senderId = GetCurrentUserId();

        var chat = await _chatService.GetChatByIdAsync(chatId);
        if (chat == null)
        {
            return NotFound(new { message = "Chat not found" });
        }

        if (chat.ParticipantId != senderId && chat.CreatorId != senderId)
        {
            return Forbid();
        }

        if (request.ContentType != "text")
        {
            if (request.Message?.Length > 10 * 1024 * 1024 * 4 / 3)
            {
                return BadRequest("File size exceeds 5MB limit. PAY 10000$ to unlock premium :]");
            }
        }

        if (string.IsNullOrEmpty(Converter.GetStringFromBytes(request?.Message)))
        {
            return BadRequest(new { message = "Invalid message payload (expected Base64)" });
        }

        var adresseeId = 0;
        if (chat.ParticipantId == senderId)
            adresseeId = chat.CreatorId;
        else
            adresseeId = chat.ParticipantId;

        var messageEvent = new ChatMessageEvent
        {
            ChatId = chatId,
            SenderId = senderId,
            Type = ChatEventType.Message,
            Content = request.Message,
            SentAt = DateTime.UtcNow,
            ContentType = request.ContentType?.StartsWith(".") == true ? request.ContentType : "text",
            FileName = request.FileName
        };
        if (chat == null || chat.State != ChatState.Accepted)
            return BadRequest(new { message = "You can't send messages yet" });

        await _queueService.EnqueueChatEventAsync(adresseeId.ToString(), messageEvent);

        return Ok();
    }

    [HttpGet("info/{chatId}")]
    public async Task<IActionResult> GetChatInfo(int chatId)
    {
        try
        {
            var currentUserId = GetCurrentUserId();
            var chat = await _chatService.GetChatByIdAsync(chatId);

            if (chat == null)
            {
                return NotFound(new { message = "Chat not found" });
            }

            if (chat.CreatorId != currentUserId && chat.ParticipantId != currentUserId)
            {
                return Forbid();
            }

            var otherUserId = chat.CreatorId == currentUserId ? chat.ParticipantId : chat.CreatorId;
            var otherUser = await _userService.GetUserByIdAsync(otherUserId);

            if (otherUser == null)
            {
                return BadRequest(new { message = "Chat participant not found" });
            }

            return Ok(new
            {
                id = chat.Id,
                name = chat.Name,
                state = (int)(chat.State),
                algorithm = chat.Algorithm,
                padding = chat.Padding,
                modeCipher = chat.ModeCipher,
                createdAt = chat.CreatedAt,
                participantId = chat.ParticipantId,
                creatorId = chat.CreatorId,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving chat info");
            return StatusCode(500, new { message = "An error occurred while retrieving chat information" });
        }
    }
}