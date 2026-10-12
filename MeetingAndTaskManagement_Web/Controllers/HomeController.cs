using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Web.ApiClients;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers;

// Trang chủ / Tổng quan: số liệu phòng, lịch họp hôm nay và các phòng nổi bật
public class HomeController : Controller
{
    private readonly ApiClient _apiClient;

    public HomeController(ApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    // Admin có khu riêng nên vào trang chủ sẽ được đưa sang khu quản trị; Admin vẫn dùng được Lịch, Cuộc họp, Công việc qua menu
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Admin"))
        {
            return RedirectToAction("Index", "Home", new { area = "Admin" });
        }

        // FR-RPT-01: phần công việc của dashboard (việc sắp đến hạn, quá hạn, số việc theo trạng thái)
        ViewData["TaskDashboard"] = await _apiClient.GetAsync<TaskDashboardDTO>("dashboard/tasks");
        return View(await _apiClient.GetAsync<DashboardDTO>("dashboard"));
    }
}
