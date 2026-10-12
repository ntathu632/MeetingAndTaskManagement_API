using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MeetingAndTaskManagement_Web.Models.Tasks
{
    // Bộ lọc của SCR-15; giữ nguyên khi chuyển tab và chuyển trang
    public class TaskFilterViewModel
    {
        public TaskListScope Scope { get; set; } = TaskListScope.Mine;
        // Chọn một dự án thì danh sách chuyển sang phạm vi "theo dự án"
        public int? ProjectId { get; set; }
        public string? Keyword { get; set; }
        public WorkTaskStatus? Status { get; set; }
        public TaskPriority? Priority { get; set; }
        public bool Overdue { get; set; }
        public bool Completed { get; set; }
        public int Page { get; set; } = 1;
    }

    public class TaskListViewModel
    {
        public TaskFilterViewModel Filter { get; set; } = new();
        public List<TaskListItemDTO> Tasks { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
        public List<SelectListItem> ProjectOptions { get; set; } = new();
    }

    // SCR-17: form tạo / sửa công việc. Quy tắc kiểm tra giống API (BR-TSK-04, BR-GEN-04); API vẫn kiểm tra lại
    public class TaskFormViewModel : IValidatableObject
    {
        public int? Id { get; set; }

        // ETag lúc mở form sửa, gửi lại trong If-Match (SRS 9.1)
        public string? ETag { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề công việc")]
        [StringLength(200, MinimumLength = 1, ErrorMessage = "Tiêu đề dài 1–200 ký tự")]
        [Display(Name = "Tiêu đề")]
        public string Title { get; set; } = string.Empty;

        [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự")]
        [Display(Name = "Mô tả")]
        public string? Description { get; set; }

        [Display(Name = "Dự án")]
        public int? ProjectId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn người được giao")]
        [Display(Name = "Người được giao")]
        public int? AssigneeId { get; set; }

        [Display(Name = "Ngày bắt đầu")]
        public DateOnly? StartDate { get; set; }

        [Display(Name = "Hạn chót")]
        public DateOnly? DueDate { get; set; }

        [Display(Name = "Độ ưu tiên")]
        public TaskPriority Priority { get; set; } = TaskPriority.Medium;

        [Display(Name = "Yêu cầu người giao duyệt khi hoàn thành")]
        public bool RequireApproval { get; set; }

        // Dữ liệu cho các ô chọn, không đến từ form
        public List<SelectListItem> ProjectOptions { get; set; } = new();
        public List<SelectListItem> AssigneeOptions { get; set; } = new();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (StartDate != null && DueDate != null && DueDate < StartDate)
            {
                yield return new ValidationResult("Hạn chót không được trước ngày bắt đầu", new[] { nameof(DueDate) });
            }
        }
    }

    // SCR-18: chi tiết công việc; ETag dùng cho các nút đổi trạng thái, xóa
    public class TaskDetailsViewModel
    {
        public TaskDTO Task { get; set; } = null!;
        public string ETag { get; set; } = string.Empty;
        // Một trang lịch sử thay đổi, mới nhất trước (FR-TSK-14)
        public List<TaskHistoryDTO> History { get; set; } = new();
        public PaginationViewModel HistoryPagination { get; set; } = null!;
        // Người dùng có thể thêm làm người theo dõi; chỉ có khi người xem là người giao hoặc Admin (FR-TSK-12)
        public List<SelectListItem> WatcherOptions { get; set; } = new();
        // Danh mục nhãn để chọn khi gắn nhãn (FR-TSK-15); rỗng nếu người xem không gắn được
        public List<MeetingAndTaskManagement_Contracts.DTO.Labels.LabelDTO> LabelOptions { get; set; } = new();
        // Một trang bình luận, cũ nhất trước (FR-TSK-11)
        public List<TaskCommentDTO> Comments { get; set; } = new();
        public PaginationViewModel CommentPagination { get; set; } = null!;
        // Người có thể nhắc tên trong bình luận: người giao, người được giao, người theo dõi; API bỏ qua người không xem được công việc
        public List<SelectListItem> MentionOptions { get; set; } = new();
    }

    // SCR-16: bảng Kanban theo dự án hoặc "việc của tôi"
    public class TaskBoardViewModel
    {
        public TaskBoardDTO Board { get; set; } = new();
        public List<SelectListItem> ProjectOptions { get; set; } = new();
    }

    // Body của POST /ajax/tasks/{id}/status (SRS 9.3)
    public class TaskStatusAjaxRequest
    {
        // Tên trạng thái, ví dụ "InProgress"
        public string? Status { get; set; }
        public string? Reason { get; set; }
        public string? ETag { get; set; }
    }

    // Body của POST /ajax/tasks/{id}/position (SRS 9.3)
    public class TaskPositionAjaxRequest
    {
        public int? AfterTaskId { get; set; }
    }

    public class TaskDeleteConfirmViewModel
    {
        public int TaskId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string ETag { get; set; } = string.Empty;
    }
}
