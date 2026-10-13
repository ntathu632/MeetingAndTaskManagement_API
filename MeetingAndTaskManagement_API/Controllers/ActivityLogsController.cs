using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Nhật ký hoạt động của hệ thống, chỉ Admin được xem.
    [ApiController]
    [Route("api/v1/admin/activity-logs")]
    [Authorize(Roles = nameof(Role.Admin))]
    public class ActivityLogsController : ControllerBase
    {
        private readonly IActivityLogService _activityLogService;

        public ActivityLogsController(IActivityLogService activityLogService)
        {
            _activityLogService = activityLogService;
        }

        // FR-SYS-01: nhật ký không sửa, không xóa được qua giao diện nên chỉ có endpoint đọc
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<ActivityLogDTO>>> GetList([FromQuery] ActivityLogQueryDTO query)
        {
            return Ok(await _activityLogService.GetListAsync(query));
        }

        // Số thao tác từng ngày trong N ngày gần nhất (mặc định 7, tối đa 31), cho biểu đồ ở Tổng quan
        [HttpGet("daily")]
        public async Task<ActionResult<List<ActivityLogDailyDTO>>> GetDaily([FromQuery] int days = 7)
        {
            return Ok(await _activityLogService.GetDailyAsync(days));
        }

        // Mỗi người dùng một dòng: số thao tác và lần hoạt động gần nhất; xem chi tiết dùng GET /admin/activity-logs?userId=
        [HttpGet("users")]
        public async Task<ActionResult<PagedResultDTO<ActivityLogUserSummaryDTO>>> GetUserSummaries([FromQuery] int page = 1, [FromQuery] int pageSize = ActivityLogQueryDTO.DefaultPageSize)
        {
            return Ok(await _activityLogService.GetUserSummariesAsync(page, pageSize));
        }
    }
}
