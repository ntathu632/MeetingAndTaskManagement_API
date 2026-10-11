using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 99 – 102 (FR-NTF-01, 02, 03, 06): chỉ làm việc với thông báo của chính người đăng nhập
    [ApiController]
    [Route("api/v1/notifications")]
    [Authorize]
    public class NotificationsController : ControllerBase
    {
        private readonly INotificationService _notificationService;

        public NotificationsController(INotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<NotificationDTO>>> GetList([FromQuery] NotificationQueryDTO query)
        {
            return Ok(await _notificationService.GetListAsync(GetUserId(), query));
        }

        [HttpGet("unread-count")]
        public async Task<ActionResult<UnreadCountDTO>> GetUnreadCount()
        {
            return Ok(await _notificationService.GetUnreadCountAsync(GetUserId()));
        }

        [HttpPost("{id:int}/read")]
        public async Task<IActionResult> MarkRead(int id)
        {
            await _notificationService.MarkReadAsync(GetUserId(), id);
            return NoContent();
        }

        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            await _notificationService.MarkAllReadAsync(GetUserId());
            return NoContent();
        }

        [HttpGet("settings")]
        public async Task<ActionResult<NotificationSettingsDTO>> GetSettings()
        {
            return Ok(await _notificationService.GetSettingsAsync(GetUserId()));
        }

        [HttpPut("settings")]
        public async Task<ActionResult<NotificationSettingsDTO>> UpdateSettings(UpdateNotificationSettingsRequestDTO request)
        {
            return Ok(await _notificationService.UpdateSettingsAsync(GetUserId(), request));
        }

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
