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
        private const int PageSize = 10;
        // API tối đa 100 người dùng một trang; đủ cho danh sách chọn người thực hiện của nhóm nhỏ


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

        // Lưu cấu hình hệ thống (giờ làm việc, ngày làm việc, thời gian nhắc họp). Ô ngày làm việc không tích gì thì form không gửi trường này, nên gán danh sách rỗng để tránh null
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

        // Đường dẫn tới một trang của nhật ký, giữ mọi bộ lọc. Không dùng Url.Action với "Action" vì trùng khóa định tuyến "action"
        private string ActivityLogsUrl(ActivityLogFilterViewModel filter, int page)
        {
            var query = new Dictionary<string, string?>
            {
                ["UserId"] = filter.UserId?.ToString(),
                ["Search"] = filter.Search,
                ["DepartmentId"] = filter.DepartmentId?.ToString(),
                ["Action"] = filter.Action,
                ["AdminOverride"] = filter.AdminOverride,
                ["From"] = filter.From?.ToString("yyyy-MM-dd"),
                ["To"] = filter.To?.ToString("yyyy-MM-dd"),
                ["page"] = page.ToString()
            };
            return QueryHelpers.AddQueryString(Url.Action(nameof(ActivityLogs))!,
                query.Where(p => !string.IsNullOrWhiteSpace(p.Value)).ToDictionary(p => p.Key, p => p.Value));
        }

        // Gợi ý người dùng khi gõ ở ô tìm kiếm của nhật ký (tối đa 8 người, kèm phòng ban để phân biệt)
        [HttpGet]
        public async Task<IActionResult> UserSuggestions(string? term)
        {
            term = term?.Trim();
            if (string.IsNullOrEmpty(term) || term.Length > 100)
            {
                return Json(Array.Empty<object>());
            }

            var url = QueryHelpers.AddQueryString("users", new Dictionary<string, string?> { ["keyword"] = term, ["pageSize"] = "8", ["sortBy"] = "fullName" });
            var result = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>(url);
            return Json(result.Items.Select(u => new { id = u.Id, name = u.FullName, department = u.DepartmentName, email = u.Email }));
        }

        // Nhật ký hoạt động: lọc theo người, từ khóa, phòng ban, loại thao tác, quyền admin và khoảng ngày; phân trang
        public async Task<IActionResult> ActivityLogs([FromQuery] ActivityLogFilterViewModel filter)
        {
            var query = new Dictionary<string, string?>
            {
                ["userId"] = filter.UserId?.ToString(),
                ["search"] = filter.Search?.Trim(),
                ["departmentId"] = filter.DepartmentId?.ToString(),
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

            UserDTO? selectedUser = null;
            if (filter.UserId != null)
            {
                try
                {
                    selectedUser = await _apiClient.GetAsync<UserDTO>($"users/{filter.UserId}");
                }
                catch (ApiException exception) when (exception.Status == StatusCodes.Status404NotFound)
                {
                    // Người đã bị xóa khỏi hệ thống: vẫn lọc theo mã, chỉ không có tên để hiển thị
                }
            }

            var departments = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");

            return View(new ActivityLogListViewModel
            {
                Filter = filter,
                DepartmentOptions = DepartmentSelectList.FromTree(departments),
                Logs = result.Items,
                SelectedUser = selectedUser,
                ActionOptions = ActivityActions.All.Select(a => new SelectListItem(ActivityLabels.Action(a), a)).ToList(),
                Pagination = new PaginationViewModel(result.Page, result.TotalPages, result.TotalItems, page => ActivityLogsUrl(filter, page))
            });
        }
    }
}
