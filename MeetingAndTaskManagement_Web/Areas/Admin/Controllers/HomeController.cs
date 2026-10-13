using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Web.ApiClients;
using MeetingAndTaskManagement_Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Controllers
{
    // Trang chủ khu quản trị: số liệu nhanh, người dùng theo vai trò, cấu hình hiện tại và hoạt động gần đây (chỉ Admin)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class HomeController : Controller
    {
        private readonly ApiClient _apiClient;

        public HomeController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        // Trang tổng quan của Admin: gom số liệu người dùng (theo trạng thái, vai trò), phòng ban, phòng, thiết bị, nhãn, cấu hình và vài nhật ký gần nhất. Mỗi số lấy bằng một lần gọi API với pageSize=1
        public async Task<IActionResult> Index()
        {
            var allUsers = await CountUsersAsync(string.Empty);
            var activeUsers = await CountUsersAsync("&isActive=true");
            var inactiveUsers = await CountUsersAsync("&isActive=false");
            var admins = await CountUsersAsync("&isActive=true&role=Admin");
            var managers = await CountUsersAsync("&isActive=true&role=Manager");
            var members = await CountUsersAsync("&isActive=true&role=Member");
            var departments = await _apiClient.GetAsync<List<DepartmentTreeNodeDTO>>("departments");
            var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>("rooms?pageSize=1");
            var dashboard = await _apiClient.GetAsync<DashboardDTO>("dashboard");
            var equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment");
            var labels = await _apiClient.GetAsync<List<LabelDTO>>("labels");
            var settings = await _apiClient.GetAsync<SystemSettingsDTO>("admin/settings");
            var logs = await _apiClient.GetAsync<PagedResultDTO<ActivityLogDTO>>("admin/activity-logs?page=1&pageSize=8");

            return View(new AdminHomeViewModel
            {
                TotalUsers = allUsers,
                ActiveUsers = activeUsers,
                InactiveUsers = inactiveUsers,
                AdminCount = admins,
                ManagerCount = managers,
                MemberCount = members,
                Departments = CountDepartments(departments),
                Rooms = rooms.TotalItems,
                AvailableRooms = dashboard.AvailableRooms,
                UtilizationPercent = dashboard.UtilizationPercent,
                Equipment = equipment.Count,
                Labels = labels.Count,
                Settings = settings,
                RecentLogs = logs.Items
            });
        }

        // Đếm người dùng theo bộ lọc bằng cách xin 1 bản ghi và đọc TotalItems
        private async Task<int> CountUsersAsync(string filter)
        {
            return (await _apiClient.GetAsync<PagedResultDTO<UserDTO>>($"users?pageSize=1{filter}")).TotalItems;
        }

        // Đếm số phòng ban trong cây (đệ quy: 1 cho nút này + các nút con)
        private static int CountDepartments(List<DepartmentTreeNodeDTO> nodes)
        {
            return nodes.Sum(n => 1 + CountDepartments(n.Children));
        }
    }
}
