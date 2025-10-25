using System.Security.Claims;
using SecureChat.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SecureChat.Server.Services;

namespace SecureChat.Server.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class EventsController : ControllerBase
    {
        private readonly ILogger<EventsController> _logger;
        private readonly RedisConsumerService _consumerService;

        public EventsController(RedisConsumerService consumerService, ILogger<EventsController> logger)
        {
            _consumerService = consumerService;
            _logger = logger;
        }

        [HttpGet("messages")]
        public async Task<IActionResult> PollMessages(CancellationToken ct = default)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            _logger.LogInformation("Long poll started for user {UserId}", userId);
           
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            try
            {
                var messages = await _consumerService.ConsumeAllAvailableAsync(userId, TimeSpan.FromSeconds(10), ct);
                if(messages.Any())
                {
                    _logger.LogInformation("Messages found for user {UserId}: {Count}", userId, messages.Count);
                    return Ok(messages);
                }
                else
                {
                    _logger.LogInformation("No messages for user {UserId} (timeout)", userId);
                    return NoContent();
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Long poll cancelled for user {UserId}", userId);
                return NoContent();
            }
        }
    }
}


