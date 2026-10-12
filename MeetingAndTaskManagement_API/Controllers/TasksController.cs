using System.IdentityModel.Tokens.Jwt;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Tasks;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MeetingAndTaskManagement_API.Controllers
{
    [ApiController]
    [Route("api/v1/tasks")]
    [Authorize]
    public class TasksController : ControllerBase
    {
        private readonly ITaskService _taskService;

        public TasksController(ITaskService taskService)
        {
            _taskService = taskService;
        }

        // FR-TSK-08, 09
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<TaskListItemDTO>>> GetList([FromQuery] TaskQueryDTO query)
        {
            return Ok(await _taskService.GetListAsync(GetUserId(), IsAdmin(), query));
        }

        // FR-TSK-01, 02
        [HttpPost]
        public async Task<ActionResult<TaskDTO>> Create(SaveTaskRequestDTO request)
        {
            var result = await _taskService.CreateAsync(GetUserId(), IsAdmin(), request);
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Task.Id }, result.Task);
        }

        // FR-TSK-07: không có projectId là bảng "việc của tôi"
        [HttpGet("board")]
        public async Task<ActionResult<TaskBoardDTO>> GetBoard([FromQuery] int? projectId)
        {
            return Ok(await _taskService.GetBoardAsync(GetUserId(), IsAdmin(), projectId));
        }

        // FR-TSK-08, 09
        [HttpGet("{id:int}")]
        public async Task<ActionResult<TaskDTO>> Get(int id)
        {
            return RespondWith(await _taskService.GetAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-TSK-03: bắt buộc If-Match
        [HttpPut("{id:int}")]
        public async Task<ActionResult<TaskDTO>> Update(int id, SaveTaskRequestDTO request)
        {
            return RespondWith(await _taskService.UpdateAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // FR-TSK-16: bắt buộc If-Match
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _taskService.DeleteAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion());
            return NoContent();
        }

        // FR-TSK-04: bắt buộc If-Match
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult<TaskDTO>> ChangeStatus(int id, ChangeTaskStatusRequestDTO request)
        {
            return RespondWith(await _taskService.ChangeStatusAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // FR-TSK-05: bắt buộc If-Match
        [HttpPatch("{id:int}/completion")]
        public async Task<ActionResult<TaskDTO>> SetCompletion(int id, SetTaskCompletionRequestDTO request)
        {
            return RespondWith(await _taskService.SetCompletionAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request.Completed));
        }

        [HttpPost("{id:int}/review")]
        public async Task<ActionResult<TaskDTO>> Review(int id, ReviewTaskRequestDTO request)
        {
            return RespondWith(await _taskService.ReviewAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // FR-TSK-06: bắt buộc If-Match
        [HttpPatch("{id:int}/progress")]
        public async Task<ActionResult<TaskDTO>> UpdateProgress(int id, UpdateTaskProgressRequestDTO request)
        {
            return RespondWith(await _taskService.UpdateProgressAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // FR-TSK-14
        [HttpGet("{id:int}/history")]
        public async Task<ActionResult<PagedResultDTO<TaskHistoryDTO>>> GetHistory(
            int id, [FromQuery] int page = 1, [FromQuery] int pageSize = TaskQueryDTO.DefaultPageSize)
        {
            return Ok(await _taskService.GetHistoryAsync(id, GetUserId(), IsAdmin(), page, pageSize));
        }

        // FR-TSK-11
        [HttpGet("{id:int}/comments")]
        public async Task<ActionResult<PagedResultDTO<TaskCommentDTO>>> GetComments(
            int id, [FromQuery] int page = 1, [FromQuery] int pageSize = TaskQueryDTO.DefaultPageSize)
        {
            return Ok(await _taskService.GetCommentsAsync(id, GetUserId(), IsAdmin(), page, pageSize));
        }

        // FR-TSK-11
        [HttpPost("{id:int}/comments")]
        public async Task<ActionResult<TaskCommentDTO>> AddComment(int id, SaveTaskCommentRequestDTO request)
        {
            var comment = await _taskService.AddCommentAsync(id, GetUserId(), IsAdmin(), request);
            return CreatedAtAction(nameof(GetComments), new { id }, comment);
        }

        // FR-TSK-11
        [HttpPut("{id:int}/comments/{commentId:int}")]
        public async Task<ActionResult<TaskCommentDTO>> UpdateComment(int id, int commentId, SaveTaskCommentRequestDTO request)
        {
            return Ok(await _taskService.UpdateCommentAsync(id, commentId, GetUserId(), IsAdmin(), request));
        }

        // FR-TSK-11
        [HttpDelete("{id:int}/comments/{commentId:int}")]
        public async Task<IActionResult> DeleteComment(int id, int commentId)
        {
            await _taskService.DeleteCommentAsync(id, commentId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // FR-TSK-12
        [HttpGet("{id:int}/watchers")]
        public async Task<ActionResult<List<TaskWatcherDTO>>> GetWatchers(int id)
        {
            return Ok(await _taskService.GetWatchersAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-TSK-12: 201 khi vừa thêm, 200 khi người đó đã theo dõi từ trước
        [HttpPost("{id:int}/watchers")]
        public async Task<ActionResult<TaskWatcherDTO>> AddWatcher(int id, AddTaskWatcherRequestDTO request)
        {
            var (watcher, created) = await _taskService.AddWatcherAsync(id, GetUserId(), IsAdmin(), request);
            return created ? CreatedAtAction(nameof(GetWatchers), new { id }, watcher) : Ok(watcher);
        }

        // FR-TSK-12
        [HttpDelete("{id:int}/watchers/{userId:int}")]
        public async Task<IActionResult> RemoveWatcher(int id, int userId)
        {
            await _taskService.RemoveWatcherAsync(id, userId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // FR-TSK-15: thay toàn bộ nhãn của công việc
        [HttpPut("{id:int}/labels")]
        public async Task<ActionResult<List<LabelDTO>>> SetLabels(int id, SetTaskLabelsRequestDTO request)
        {
            return Ok(await _taskService.SetLabelsAsync(id, GetUserId(), IsAdmin(), request));
        }

        // FR-TSK-10
        [HttpGet("{id:int}/checklist")]
        public async Task<ActionResult<List<ChecklistItemDTO>>> GetChecklist(int id)
        {
            return Ok(await _taskService.GetChecklistAsync(id, GetUserId(), IsAdmin()));
        }

        // FR-TSK-10
        [HttpPost("{id:int}/checklist")]
        public async Task<ActionResult<ChecklistItemDTO>> AddChecklistItem(int id, AddChecklistItemRequestDTO request)
        {
            var item = await _taskService.AddChecklistItemAsync(id, GetUserId(), IsAdmin(), request);
            return CreatedAtAction(nameof(GetChecklist), new { id }, item);
        }

        // FR-TSK-10
        [HttpPut("{id:int}/checklist/{itemId:int}")]
        public async Task<ActionResult<ChecklistItemDTO>> UpdateChecklistItem(int id, int itemId, UpdateChecklistItemRequestDTO request)
        {
            return Ok(await _taskService.UpdateChecklistItemAsync(id, itemId, GetUserId(), IsAdmin(), request));
        }

        // FR-TSK-10
        [HttpDelete("{id:int}/checklist/{itemId:int}")]
        public async Task<IActionResult> DeleteChecklistItem(int id, int itemId)
        {
            await _taskService.DeleteChecklistItemAsync(id, itemId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // FR-TSK-17: không cần If-Match (SRS 8.1)
        [HttpPatch("{id:int}/position")]
        public async Task<ActionResult<TaskDTO>> Move(int id, MoveTaskRequestDTO request)
        {
            return RespondWith(await _taskService.MoveAsync(id, GetUserId(), IsAdmin(), request));
        }

        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Trả 200 kèm chi tiết công việc và ETag mới
        private ActionResult<TaskDTO> RespondWith(TaskGetResult result)
        {
            Response.Headers.ETag = result.ETag;
            return Ok(result.Task);
        }

        private byte[] GetExpectedRowVersion()
        {
            var header = Request.Headers.IfMatch.ToString();
            if (string.IsNullOrWhiteSpace(header))
            {
                throw new AppException(ErrorCodes.PreconditionRequired);
            }

            var value = header.Trim();
            if (value.StartsWith("W/", StringComparison.Ordinal))
            {
                value = value[2..];
            }
            value = value.Trim('"');

            var buffer = new byte[16];
            return Convert.TryFromBase64String(value, buffer, out var written) && written == 8
                ? buffer[..written]
                : throw new AppException(ErrorCodes.ValidationError, "Giá trị If-Match không hợp lệ");
        }

        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
