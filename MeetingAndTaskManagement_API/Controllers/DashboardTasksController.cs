using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Dashboard;
using MeetingAndTaskManagement_Contracts.DTO.Dashboard;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // FR-RPT-01: phần công việc của dashboard cá nhân; chỉ trả dữ liệu của chính người đăng nhập (BR-RPT-04)
    [ApiController]
    [Route("api/v1/dashboard/tasks")]
    [Authorize]
    public class DashboardTasksController : ControllerBase
    {
        private readonly ITaskDashboardService _taskDashboardService;

        public DashboardTasksController(ITaskDashboardService taskDashboardService)
        {
            _taskDashboardService = taskDashboardService;
        }

        // Số liệu công việc trên tổng quan: việc của tôi theo trạng thái, việc sắp đến hạn và quá hạn.
        [HttpGet]
        public async Task<ActionResult<TaskDashboardDTO>> Get()
        {
            // Lấy id người dùng từ claim "sub" trong JWT, không có thì trả 401.
            var userId = int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var value)
                ? value
                : throw new AppException(ErrorCodes.Unauthorized);
            return Ok(await _taskDashboardService.GetAsync(userId));
        }
    }
}
