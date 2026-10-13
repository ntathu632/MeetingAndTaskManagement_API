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

        // Danh sách thông báo của tôi, có phân trang và lọc đã đọc/chưa đọc.
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<NotificationDTO>>> GetList([FromQuery] NotificationQueryDTO query)
        {
            return Ok(await _notificationService.GetListAsync(GetUserId(), query));
        }

        // Số thông báo chưa đọc, hiển thị trên chuông.
        [HttpGet("unread-count")]
        public async Task<ActionResult<UnreadCountDTO>> GetUnreadCount()
        {
            return Ok(await _notificationService.GetUnreadCountAsync(GetUserId()));
        }

        // Đánh dấu một thông báo là đã đọc.
        [HttpPost("{id:int}/read")]
        public async Task<IActionResult> MarkRead(int id)
        {
            await _notificationService.MarkReadAsync(GetUserId(), id);
            return NoContent();
        }

        // Đánh dấu tất cả thông báo của tôi là đã đọc.
        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            await _notificationService.MarkAllReadAsync(GetUserId());
            return NoContent();
        }

        // Cài đặt nhận thông báo của tôi (loại nào bật/tắt, nhắc họp trước bao nhiêu phút).
        [HttpGet("settings")]
        public async Task<ActionResult<NotificationSettingsDTO>> GetSettings()
        {
            return Ok(await _notificationService.GetSettingsAsync(GetUserId()));
        }

        // Lưu cài đặt thông báo.
        [HttpPut("settings")]
        public async Task<ActionResult<NotificationSettingsDTO>> UpdateSettings(UpdateNotificationSettingsRequestDTO request)
        {
            return Ok(await _notificationService.UpdateSettingsAsync(GetUserId(), request));
        }

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
