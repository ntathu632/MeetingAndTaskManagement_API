using System.Diagnostics;
using MeetingAndTaskManagement_Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_Web.Controllers
{
    // SCR-29: trang lỗi chung, mọi người đều xem được (kể cả khi chưa đăng nhập)
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public class ErrorController : Controller
    {
        // Dùng cho UseStatusCodePagesWithReExecute (404 và các mã lỗi khác)
        public IActionResult Index(int? statusCode)
        {
            return StatusView(statusCode ?? StatusCodes.Status500InternalServerError);
        }

        // Đích của AccessDeniedPath: đã đăng nhập nhưng không đủ quyền
        public IActionResult AccessDenied()
        {
            return StatusView(StatusCodes.Status403Forbidden);
        }

        // Đích của UseExceptionHandler
        public IActionResult ServerError()
        {
            return StatusView(StatusCodes.Status500InternalServerError);
        }

        // Dựng trang lỗi theo mã trạng thái, giữ nguyên mã đó ở response
        private IActionResult StatusView(int statusCode)
        {
            var (title, message) = statusCode switch
            {
                StatusCodes.Status403Forbidden => ("Không có quyền truy cập", "Bạn không có quyền xem trang này."),
                StatusCodes.Status404NotFound => ("Không tìm thấy trang", "Trang bạn tìm không tồn tại hoặc đã bị xóa."),
                _ => ("Đã có lỗi xảy ra", "Hệ thống gặp sự cố, vui lòng thử lại sau.")
            };

            Response.StatusCode = statusCode;
            return View("Index", new ErrorViewModel
            {
                StatusCode = statusCode,
                Title = title,
                Message = message,
                TraceId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}
