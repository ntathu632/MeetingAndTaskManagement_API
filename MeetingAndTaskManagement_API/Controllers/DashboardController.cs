using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Số liệu trang chủ: chỉ cuộc họp của chính người đăng nhập, số liệu phòng chung cho cả công ty
    [ApiController]
    [Route("api/v1/dashboard")]
    [Authorize]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;

        public DashboardController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        // Số liệu trang tổng quan của người đang đăng nhập.
        [HttpGet]
        public async Task<ActionResult<DashboardDTO>> Get()
        {
            // Lấy id người dùng từ claim "sub" trong JWT, không có thì trả 401.
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            return Ok(await _dashboardService.GetAsync(userId));
        }
    }
}
