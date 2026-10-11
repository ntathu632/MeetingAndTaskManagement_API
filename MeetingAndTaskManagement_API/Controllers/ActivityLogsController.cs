using MeetingAndTaskManagement_API.Services.System;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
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
    }
}
