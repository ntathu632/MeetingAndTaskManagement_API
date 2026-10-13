using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    // Endpoint 60 – 62 (FR-MIN-02, FR-MIN-08). Tạo công việc mới từ cuộc họp: POST /meetings/{id}/tasks
    // (SRS 8.2 endpoint 75 gộp vào POST /tasks với meetingId; ở đây tách riêng để không đụng vào TasksController)
    [ApiController]
    [Route("api/v1/meetings/{meetingId:int}")]
    [Authorize]
    public class MeetingTasksController : ControllerBase
    {
        private readonly IMeetingTaskService _meetingTaskService;

        public MeetingTasksController(IMeetingTaskService meetingTaskService)
        {
            _meetingTaskService = meetingTaskService;
        }

        // Danh sách việc cần làm sau họp của một cuộc họp.
        [HttpGet("tasks")]
        public async Task<ActionResult<List<MeetingTaskDTO>>> GetList(int meetingId)
        {
            return Ok(await _meetingTaskService.ListAsync(meetingId, GetUserId(), IsAdmin()));
        }

        // Tạo việc mới ngay từ cuộc họp (chủ trì hoặc thư ký, khi cuộc họp đang diễn ra). Trả 201 kèm đường dẫn tới công việc vừa tạo.
        [HttpPost("tasks")]
        public async Task<ActionResult<MeetingTaskDTO>> Create(int meetingId, CreateMeetingTaskRequestDTO request)
        {
            var task = await _meetingTaskService.CreateAsync(meetingId, GetUserId(), IsAdmin(), request);
            return Created($"/api/v1/tasks/{task.TaskId}", task);
        }

        // Gắn một công việc đã có sẵn vào cuộc họp.
        [HttpPost("linked-tasks")]
        public async Task<ActionResult<MeetingTaskDTO>> Link(int meetingId, LinkTaskRequestDTO request)
        {
            return Ok(await _meetingTaskService.LinkAsync(meetingId, GetUserId(), IsAdmin(), request.TaskId!.Value));
        }

        // Gỡ liên kết công việc khỏi cuộc họp. Công việc vẫn còn, chỉ mất liên kết.
        [HttpDelete("linked-tasks/{taskId:int}")]
        public async Task<IActionResult> Unlink(int meetingId, int taskId)
        {
            await _meetingTaskService.UnlinkAsync(meetingId, GetUserId(), IsAdmin(), taskId);
            return NoContent();
        }

        // Người gọi có vai trò Admin hay không, để Service mở rộng phạm vi xem/sửa.
        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
