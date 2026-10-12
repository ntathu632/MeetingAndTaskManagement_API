using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Reports;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using MeetingAndTaskManagement_Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // Trang chủ khu quản trị: số liệu nhanh, biểu đồ phòng họp và hoạt động theo người dùng (chỉ Admin)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class HomeController : Controller
    {
        private static readonly int[] DayChoices = { 7, 30, 90 };
        // Số người mỗi trang của thẻ hoạt động, vừa với chiều cao hai biểu đồ bên cạnh
        private const int ActivityPageSize = 8;

        private readonly ApiClient _apiClient;

        public HomeController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> Index(int days = 30, int page = 1)
        {
            days = DayChoices.Contains(days) ? days : 30;
            page = Math.Max(page, 1);
            // BR-GEN-01: ngày tính theo giờ Việt Nam
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

            var allUsers = await CountUsersAsync(string.Empty);
            var activeUsers = await CountUsersAsync("&isActive=true");
            var inactiveUsers = await CountUsersAsync("&isActive=false");
            var departments = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>("rooms?pageSize=1");
            var dashboard = await _apiClient.GetAsync<DashboardDTO>("dashboard");
            var equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment?includeInactive=true");
            var roomReport = await _apiClient.GetAsync<RoomReportDTO>($"reports/rooms?from={today.AddDays(-(days - 1)):yyyy-MM-dd}&to={today:yyyy-MM-dd}");
            var activities = await _apiClient.GetAsync<PagedResultDTO<ActivityLogUserSummaryDTO>>($"admin/activity-logs/users?page={page}&pageSize={ActivityPageSize}");

            return View(new AdminHomeViewModel
            {
                TotalUsers = allUsers,
                ActiveUsers = activeUsers,
                InactiveUsers = inactiveUsers,
                Departments = CountDepartments(departments),
                Rooms = rooms.TotalItems,
                AvailableRooms = dashboard.AvailableRooms,
                UtilizationPercent = dashboard.UtilizationPercent,
                ActiveEquipment = equipment.Count(e => e.IsActive),
                InactiveEquipment = equipment.Count(e => !e.IsActive),
                Days = days,
                RoomUsage = roomReport.Rows,
                UserActivities = activities.Items,
                Pagination = new PaginationViewModel(activities.Page, activities.TotalPages, activities.TotalItems, target => Url.Action(nameof(Index), new { days, page = target })!)
            });
        }

        private async Task<int> CountUsersAsync(string filter)
        {
            return (await _apiClient.GetAsync<PagedResultDTO<UserDTO>>($"users?pageSize=1{filter}")).TotalItems;
        }

        private static int CountDepartments(List<DepartmentTreeNodeDTO> nodes)
        {
            return nodes.Sum(n => 1 + CountDepartments(n.Children));
        }
    }
}
