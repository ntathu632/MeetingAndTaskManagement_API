using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Controllers;
using MeetingAndTaskManagement_Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.WebUtilities;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // SCR-27: nhật ký hoạt động (FR-SYS-01), chỉ xem, không sửa, không xóa. SCR-28: cấu hình hệ thống (FR-SYS-02)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SystemController : Controller
    {
        private const int PageSize = 20;
        // API tối đa 100 người dùng một trang; đủ cho danh sách chọn người thực hiện của nhóm nhỏ
        private const int UserOptionCount = 100;

        private readonly ApiClient _apiClient;

        public SystemController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // SCR-28 (FR-SYS-02): giờ làm việc, ngày làm việc, thời gian nhắc họp mặc định
        [HttpGet]
        public async Task<IActionResult> Settings()
        {
            return View(await _apiClient.GetAsync<SystemSettingsDTO>("admin/settings"));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Settings(SystemSettingsDTO model)
        {
            model.WorkingDays ??= new List<int>();
            if (ModelState.IsValid)
            {
                try
                {
                    await _apiClient.PutAsync<SystemSettingsDTO>("admin/settings", model);
                    TempData[AccountController.SuccessMessageKey] = "Đã lưu cấu hình hệ thống";
                    return RedirectToAction(nameof(Settings));
                }
                catch (ApiException exception) when (ModelState.TryAddApiProblem(exception))
                {
                    // Lỗi đã nằm trong ModelState, hiển thị lại form
                }
            }

            return View(model);
        }

        public async Task<IActionResult> ActivityLogs([FromQuery] ActivityLogFilterViewModel filter)
        {
            var query = new Dictionary<string, string?>
            {
                ["userId"] = filter.UserId?.ToString(),
                ["action"] = filter.Action,
                ["adminOverride"] = filter.AdminOverride,
                ["from"] = filter.From?.ToString("yyyy-MM-dd"),
                ["to"] = filter.To?.ToString("yyyy-MM-dd"),
                ["page"] = Math.Max(filter.Page, 1).ToString(),
                ["pageSize"] = PageSize.ToString()
            };
            var url = QueryHelpers.AddQueryString("admin/activity-logs",
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
            var result = await _apiClient.GetAsync<PagedResultDTO<ActivityLogDTO>>(url);

            var users = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>($"users?pageSize={UserOptionCount}&sortBy=fullName");

            return View(new ActivityLogListViewModel
            {
                Filter = filter,
                Logs = result.Items,
                UserOptions = users.Items.Select(u => new SelectListItem(u.FullName, u.Id.ToString())).ToList(),
                ActionOptions = ActivityActions.All.Select(a => new SelectListItem(ActivityLabels.Action(a), a)).ToList(),
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page =>
                    Url.Action(nameof(ActivityLogs), new { filter.UserId, filter.Action, filter.AdminOverride, filter.From, filter.To, page })!)
            });
        }
    }
}
