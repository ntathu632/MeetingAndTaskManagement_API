using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Models;
using MeetingAndTaskManagement_Web.Models.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-19, 20: danh sách thông báo và cài đặt thông báo (FR-NTF-01, 03, 06)
    public class NotificationsController : Controller
    {
        private const int PageSize = 10;

        private readonly ApiClient _apiClient;

        public NotificationsController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Trang danh sách thông báo, lọc chỉ chưa đọc và phân trang
        public async Task<IActionResult> Index(bool unreadOnly = false, int page = 1)
        {
            var result = await _apiClient.GetAsync<PagedResultDTO<NotificationDTO>>(
                $"notifications?unreadOnly={(unreadOnly ? "true" : "false")}&page={Math.Max(page, 1)}&pageSize={PageSize}");

            return View(new NotificationListViewModel
            {
                UnreadOnly = unreadOnly,
                Notifications = result.Items,
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, p =>
                    Url.Action(nameof(Index), new { unreadOnly, page = p })!)
            });
        }

        // Bấm vào một thông báo: đánh dấu đã đọc rồi chuyển tới trang liên quan
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Open(int id, string? link)
        {
            try
            {
                await _apiClient.PostAsync($"notifications/{id}/read");
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
            {
                // Thông báo đã bị dọn; vẫn cho đi tiếp tới trang liên quan
            }

            if (!string.IsNullOrEmpty(link) && Url.IsLocalUrl(link))
            {
                return LocalRedirect(link);
            }
            return RedirectToAction(nameof(Index));
        }

        // Đánh dấu tất cả thông báo đã đọc rồi quay lại danh sách đang xem
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead(bool unreadOnly = false)
        {
            await _apiClient.PostAsync("notifications/read-all");
            return RedirectToAction(nameof(Index), new { unreadOnly });
        }

        // Các loại thông báo của chức năng không có trên giao diện Web (duyệt công việc, bình luận) không đưa vào trang cài đặt; API vẫn giữ cài đặt của chúng
        private static readonly HashSet<string> HiddenSettingTypes = new()
        {
            NotificationTypes.TaskReviewRequested, NotificationTypes.TaskReviewed,
            NotificationTypes.TaskCommented, NotificationTypes.TaskMentioned
        };

        // Trang cài đặt: thời gian nhắc họp và bật/tắt từng loại thông báo (trong ứng dụng, email)
        [HttpGet]
        public async Task<IActionResult> Settings()
        {
            var settings = await _apiClient.GetAsync<NotificationSettingsDTO>("notifications/settings");
            return View(new NotificationSettingsViewModel
            {
                MeetingReminderMinutes = settings.MeetingReminderMinutes,
                Items = settings.Items.Where(i => !HiddenSettingTypes.Contains(i.Type)).Select(i => new NotificationSettingItemViewModel { Type = i.Type, InApp = i.InApp, Email = i.Email }).ToList()
            });
        }

        // Lưu cài đặt thông báo; API trả 400 (ví dụ thời gian nhắc không hợp lệ) thì hiện lại lý do trên trang
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Settings(NotificationSettingsViewModel model)
        {
            try
            {
                await _apiClient.PutAsync<NotificationSettingsDTO>("notifications/settings", new UpdateNotificationSettingsRequestDTO
                {
                    MeetingReminderMinutes = model.MeetingReminderMinutes,
                    Items = model.Items.Select(i => new NotificationSettingItemDTO { Type = i.Type, InApp = i.InApp, Email = i.Email }).ToList()
                });
            }
            catch (ApiException exception) when (exception.Status == StatusCodes.Status400BadRequest)
            {
                TempData[AccountController.ErrorMessageKey] = exception.Problem.Detail ?? exception.Problem.Title;
                return RedirectToAction(nameof(Settings));
            }

            TempData[AccountController.SuccessMessageKey] = "Đã lưu cài đặt thông báo";
            return RedirectToAction(nameof(Settings));
        }
    }
}
