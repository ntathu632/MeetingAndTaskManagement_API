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

    public async Task<IActionResult> Index()
    {
        return View(await _apiClient.GetAsync<DashboardDTO>("dashboard"));
    }
}
