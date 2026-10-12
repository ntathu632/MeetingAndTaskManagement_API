using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Web.ApiClients;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers;

// Trang chủ / Tổng quan: số liệu phòng, lịch họp hôm nay và các phòng nổi bật (công việc của tôi không hiện ở đây, có trang Công việc riêng)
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

        return View(await _apiClient.GetAsync<DashboardDTO>("dashboard"));
    }
}
