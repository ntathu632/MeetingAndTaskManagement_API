using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models.Meetings;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SRS 9.3: chuông thông báo gọi mỗi 60 giây (FR-NTF-02)
    [Route("ajax/notifications")]
    public class NotificationsAjaxController : Controller
    {
        private const int LatestCount = 20;

        private readonly ApiClient _apiClient;

        public NotificationsAjaxController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        [HttpGet("unread-count")]
        public async Task<IActionResult> UnreadCount()
        {
            var result = await _apiClient.GetAsync<UnreadCountDTO>("notifications/unread-count");
            return Json(new { count = result.Count });
        }

        [HttpGet("latest")]
        public async Task<IActionResult> Latest()
        {
            var result = await _apiClient.GetAsync<PagedResultDTO<NotificationDTO>>($"notifications?page=1&pageSize={LatestCount}");
            return Json(result.Items.Select(n => new
            {
                id = n.Id,
                title = n.Title,
                message = n.Message,
                link = n.Link,
                isRead = n.IsRead,
                time = $"{VietnamTime.Time(n.CreatedAt)} {VietnamTime.Date(n.CreatedAt)}"
            }));
        }

        [HttpPost("{id:int}/read")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkRead(int id)
        {
            await _apiClient.PostAsync($"notifications/{id}/read");
            return NoContent();
        }
    }
}
