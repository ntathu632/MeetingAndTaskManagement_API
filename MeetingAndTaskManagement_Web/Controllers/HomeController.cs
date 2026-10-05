using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
