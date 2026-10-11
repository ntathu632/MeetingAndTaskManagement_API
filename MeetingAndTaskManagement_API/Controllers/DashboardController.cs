using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 103 (FR-RPT-01): chỉ trả dữ liệu của chính người đăng nhập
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

        [HttpGet("me")]
        public async Task<ActionResult<DashboardDTO>> GetMine()
        {
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            return Ok(await _dashboardService.GetAsync(userId));
        }
    }
}
