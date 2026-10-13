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
    // Công việc: tạo, giao, đổi trạng thái, bình luận, theo dõi, checklist, nhãn.
    // Thao tác sửa chính công việc bắt buộc If-Match; bình luận, checklist, người theo dõi và kéo thả vị trí thì không cần.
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

        // Danh sách công việc theo phạm vi (của tôi, tôi giao, theo dự án...), có lọc và phân trang. (FR-TSK-08, 09)
        [HttpGet]
        public async Task<ActionResult<PagedResultDTO<TaskListItemDTO>>> GetList([FromQuery] TaskQueryDTO query)
        {
            return Ok(await _taskService.GetListAsync(GetUserId(), IsAdmin(), query));
        }

        // Tạo công việc. Người được giao phải nằm trong phạm vi cho phép (Service kiểm tra). (FR-TSK-01, 02)
        [HttpPost]
        public async Task<ActionResult<TaskDTO>> Create(SaveTaskRequestDTO request)
        {
            var result = await _taskService.CreateAsync(GetUserId(), IsAdmin(), request);
            Response.Headers.ETag = result.ETag;
            return CreatedAtAction(nameof(Get), new { id = result.Task.Id }, result.Task);
        }

        // Bảng Kanban: công việc chia theo cột trạng thái. Không có projectId thì là bảng "việc của tôi" (FR-TSK-07).
        [HttpGet("board")]
        public async Task<ActionResult<TaskBoardDTO>> GetBoard([FromQuery] int? projectId)
        {
            return Ok(await _taskService.GetBoardAsync(GetUserId(), IsAdmin(), projectId));
        }

        // Chi tiết công việc kèm ETag. (FR-TSK-08, 09)
        [HttpGet("{id:int}")]
        public async Task<ActionResult<TaskDTO>> Get(int id)
        {
            return RespondWith(await _taskService.GetAsync(id, GetUserId(), IsAdmin()));
        }

        // Sửa công việc (tiêu đề, người nhận, hạn, ưu tiên...) (FR-TSK-03)
        [HttpPut("{id:int}")]
        public async Task<ActionResult<TaskDTO>> Update(int id, SaveTaskRequestDTO request)
        {
            return RespondWith(await _taskService.UpdateAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // Xóa công việc (FR-TSK-16)
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _taskService.DeleteAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion());
            return NoContent();
        }

        // Chuyển trạng thái theo bảng chuyển trạng thái cho phép (Cần làm, Đang làm, Chờ duyệt, Hoàn thành...) (FR-TSK-04)
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult<TaskDTO>> ChangeStatus(int id, ChangeTaskStatusRequestDTO request)
        {
            return RespondWith(await _taskService.ChangeStatusAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // Đánh dấu hoàn thành hoặc mở lại nhanh (nút "Đã xong" trên danh sách) (FR-TSK-05)
        [HttpPatch("{id:int}/completion")]
        public async Task<ActionResult<TaskDTO>> SetCompletion(int id, SetTaskCompletionRequestDTO request)
        {
            return RespondWith(await _taskService.SetCompletionAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request.Completed));
        }

        // Người giao duyệt hoặc trả lại công việc đang chờ duyệt.
        [HttpPost("{id:int}/review")]
        public async Task<ActionResult<TaskDTO>> Review(int id, ReviewTaskRequestDTO request)
        {
            return RespondWith(await _taskService.ReviewAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // Cập nhật phần trăm tiến độ (FR-TSK-06)
        [HttpPatch("{id:int}/progress")]
        public async Task<ActionResult<TaskDTO>> UpdateProgress(int id, UpdateTaskProgressRequestDTO request)
        {
            return RespondWith(await _taskService.UpdateProgressAsync(id, GetUserId(), IsAdmin(), GetExpectedRowVersion(), request));
        }

        // Lịch sử thay đổi các thuộc tính của công việc. (FR-TSK-14)
        [HttpGet("{id:int}/history")]
        public async Task<ActionResult<PagedResultDTO<TaskHistoryDTO>>> GetHistory(
            int id, [FromQuery] int page = 1, [FromQuery] int pageSize = TaskQueryDTO.DefaultPageSize)
        {
            return Ok(await _taskService.GetHistoryAsync(id, GetUserId(), IsAdmin(), page, pageSize));
        }

        // Danh sách bình luận, có phân trang. (FR-TSK-11)
        [HttpGet("{id:int}/comments")]
        public async Task<ActionResult<PagedResultDTO<TaskCommentDTO>>> GetComments(
            int id, [FromQuery] int page = 1, [FromQuery] int pageSize = TaskQueryDTO.DefaultPageSize)
        {
            return Ok(await _taskService.GetCommentsAsync(id, GetUserId(), IsAdmin(), page, pageSize));
        }

        // Thêm bình luận. Người được @nhắc trong nội dung sẽ nhận thông báo. (FR-TSK-11)
        [HttpPost("{id:int}/comments")]
        public async Task<ActionResult<TaskCommentDTO>> AddComment(int id, SaveTaskCommentRequestDTO request)
        {
            var comment = await _taskService.AddCommentAsync(id, GetUserId(), IsAdmin(), request);
            return CreatedAtAction(nameof(GetComments), new { id }, comment);
        }

        // Sửa bình luận của chính mình. (FR-TSK-11)
        [HttpPut("{id:int}/comments/{commentId:int}")]
        public async Task<ActionResult<TaskCommentDTO>> UpdateComment(int id, int commentId, SaveTaskCommentRequestDTO request)
        {
            return Ok(await _taskService.UpdateCommentAsync(id, commentId, GetUserId(), IsAdmin(), request));
        }

        // Xóa bình luận. (FR-TSK-11)
        [HttpDelete("{id:int}/comments/{commentId:int}")]
        public async Task<IActionResult> DeleteComment(int id, int commentId)
        {
            await _taskService.DeleteCommentAsync(id, commentId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // Danh sách người theo dõi công việc. (FR-TSK-12)
        [HttpGet("{id:int}/watchers")]
        public async Task<ActionResult<List<TaskWatcherDTO>>> GetWatchers(int id)
        {
            return Ok(await _taskService.GetWatchersAsync(id, GetUserId(), IsAdmin()));
        }

        // Thêm người theo dõi (FR-TSK-12)
        [HttpPost("{id:int}/watchers")]
        public async Task<ActionResult<TaskWatcherDTO>> AddWatcher(int id, AddTaskWatcherRequestDTO request)
        {
            var (watcher, created) = await _taskService.AddWatcherAsync(id, GetUserId(), IsAdmin(), request);
            return created ? CreatedAtAction(nameof(GetWatchers), new { id }, watcher) : Ok(watcher);
        }

        // Bỏ người theo dõi. (FR-TSK-12)
        [HttpDelete("{id:int}/watchers/{userId:int}")]
        public async Task<IActionResult> RemoveWatcher(int id, int userId)
        {
            await _taskService.RemoveWatcherAsync(id, userId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // Gán nhãn cho công việc, danh sách gửi lên thay hoàn toàn danh sách nhãn cũ (FR-TSK-15)
        [HttpPut("{id:int}/labels")]
        public async Task<ActionResult<List<LabelDTO>>> SetLabels(int id, SetTaskLabelsRequestDTO request)
        {
            return Ok(await _taskService.SetLabelsAsync(id, GetUserId(), IsAdmin(), request));
        }

        // Danh sách mục việc nhỏ (checklist). (FR-TSK-10)
        [HttpGet("{id:int}/checklist")]
        public async Task<ActionResult<List<ChecklistItemDTO>>> GetChecklist(int id)
        {
            return Ok(await _taskService.GetChecklistAsync(id, GetUserId(), IsAdmin()));
        }

        // Thêm mục vào checklist. (FR-TSK-10)
        [HttpPost("{id:int}/checklist")]
        public async Task<ActionResult<ChecklistItemDTO>> AddChecklistItem(int id, AddChecklistItemRequestDTO request)
        {
            var item = await _taskService.AddChecklistItemAsync(id, GetUserId(), IsAdmin(), request);
            return CreatedAtAction(nameof(GetChecklist), new { id }, item);
        }

        // Sửa mục checklist hoặc tích hoàn thành. (FR-TSK-10)
        [HttpPut("{id:int}/checklist/{itemId:int}")]
        public async Task<ActionResult<ChecklistItemDTO>> UpdateChecklistItem(int id, int itemId, UpdateChecklistItemRequestDTO request)
        {
            return Ok(await _taskService.UpdateChecklistItemAsync(id, itemId, GetUserId(), IsAdmin(), request));
        }

        // Xóa mục checklist. (FR-TSK-10)
        [HttpDelete("{id:int}/checklist/{itemId:int}")]
        public async Task<IActionResult> DeleteChecklistItem(int id, int itemId)
        {
            await _taskService.DeleteChecklistItemAsync(id, itemId, GetUserId(), IsAdmin());
            return NoContent();
        }

        // Kéo thả trên bảng Kanban: đổi cột và vị trí trong cột (FR-TSK-17)
        [HttpPatch("{id:int}/position")]
        public async Task<ActionResult<TaskDTO>> Move(int id, MoveTaskRequestDTO request)
        {
            return RespondWith(await _taskService.MoveAsync(id, GetUserId(), IsAdmin(), request));
        }

        // Người gọi có vai trò Admin hay không, để Service mở rộng phạm vi xem/sửa.
        private bool IsAdmin() => User.IsInRole(nameof(Role.Admin));

        // Trả 200 kèm chi tiết công việc và ETag mới
        // Trả công việc kèm ETag mới trong header, để client dùng cho lần sửa tiếp theo.
        private ActionResult<TaskDTO> RespondWith(TaskGetResult result)
        {
            Response.Headers.ETag = result.ETag;
            return Ok(result.Task);
        }

        // Đọc header If-Match để lấy phiên bản (RowVersion) client đang giữ, dùng cho cơ chế chống ghi đè (optimistic concurrency).
        // ETag là chuỗi base64 của RowVersion 8 byte, có thể kèm dấu nháy và tiền tố W/ nên phải gỡ ra trước khi giải mã.
        // Thiếu header trả 428, giải mã không ra đúng 8 byte trả 400. Buffer 16 byte chỉ để chứa đủ kết quả, số byte thật lấy từ biến written.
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

        // Id người đang đăng nhập nằm trong claim "sub" của JWT. Claim thiếu hoặc không phải số thì coi như chưa đăng nhập (401).
        private int GetUserId()
        {
            return int.TryParse(User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId)
                ? userId
                : throw new AppException(ErrorCodes.Unauthorized);
        }
    }
}
