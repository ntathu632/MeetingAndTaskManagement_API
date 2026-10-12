using MeetingAndTaskManagement_Contracts.DTO;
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
    // Trang chủ khu quản trị: số liệu nhanh và hoạt động gần đây (chỉ Admin)
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class HomeController : Controller
    {
        private readonly ApiClient _apiClient;

        public HomeController(ApiClient apiClient)
        {
            _apiClient = apiClient;
        }

        public async Task<IActionResult> Index()
        {
            var allUsers = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>("users?pageSize=1");
            var activeUsers = await _apiClient.GetAsync<PagedResultDTO<UserDTO>>("users?pageSize=1&isActive=true");
            var rooms = await _apiClient.GetAsync<PagedResultDTO<RoomDTO>>("rooms?pageSize=1");
            var equipment = await _apiClient.GetAsync<List<EquipmentDTO>>("equipment");
            var labels = await _apiClient.GetAsync<List<LabelDTO>>("labels");
            var logs = await _apiClient.GetAsync<PagedResultDTO<ActivityLogDTO>>("admin/activity-logs?page=1&pageSize=8");

            return View(new AdminHomeViewModel
            {
                TotalUsers = allUsers.TotalItems,
                ActiveUsers = activeUsers.TotalItems,
                Rooms = rooms.TotalItems,
                Equipment = equipment.Count,
                Labels = labels.Count,
                RecentLogs = logs.Items
            });
        }
    }
}
