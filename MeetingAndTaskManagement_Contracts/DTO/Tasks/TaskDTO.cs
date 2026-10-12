using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    public class TaskUserDTO
    {
        public int Id { get; set; }
        // Người đã vô hiệu kèm "(đã vô hiệu)", người đã ẩn danh hóa hiển thị "Người dùng đã xóa" (BR-GEN-03)
        public string FullName { get; set; } = string.Empty;
    }

    // GET /tasks/{id} (FR-TSK-08, 09)
    public class TaskDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? ProjectId { get; set; }
        public string? ProjectName { get; set; }
        public int? MeetingId { get; set; }
        public TaskUserDTO Assigner { get; set; } = new();
        public TaskUserDTO Assignee { get; set; } = new();
        public DateOnly? StartDate { get; set; }
        public DateOnly? DueDate { get; set; }
        public TaskPriority Priority { get; set; }
        public WorkTaskStatus Status { get; set; }
        public int Progress { get; set; }
        public bool RequireApproval { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string? CancelReason { get; set; }
        // Tính lúc truy vấn (BR-TSK-05); công việc không có hạn chót luôn false
        public bool IsOverdue { get; set; }
        public DateTime CreatedAt { get; set; }
        // Các trạng thái người xem được chuyển sang từ trạng thái hiện tại, để giao diện ẩn/hiện nút (SRS 9.1)
        public List<WorkTaskStatus> AllowedTransitions { get; set; } = new();
        public bool CanEdit { get; set; }
        public bool CanSetCompletion { get; set; }
        public bool CanDelete { get; set; }
        // Người giao được chấp nhận hoặc trả lại khi công việc đang Chờ duyệt (FR-TSK-05)
        public bool CanReview { get; set; }
        // Người được giao cập nhật % tiến độ khi công việc chưa Hoàn thành, chưa Hủy (FR-TSK-06)
        public bool CanUpdateProgress { get; set; }
        // Theo thứ tự hiển thị (FR-TSK-10)
        public List<ChecklistItemDTO> Checklist { get; set; } = new();
        // Người giao, người được giao, Admin thêm, sửa, xóa, đánh dấu mục checklist (SRS 3B.3)
        public bool CanManageChecklist { get; set; }
        public List<TaskWatcherDTO> Watchers { get; set; } = new();
        // Người xem đang theo dõi công việc này
        public bool IsWatching { get; set; }
        // Mọi người xem được công việc tự theo dõi hoặc bỏ theo dõi (SRS 3B.3); false khi dự án đã lưu trữ
        public bool CanWatch { get; set; }
        // Người giao và Admin thêm, bớt người theo dõi khác (SRS 3B.3)
        public bool CanManageWatchers { get; set; }
        // Người xem được công việc đều bình luận được; false khi dự án đã lưu trữ (SRS 3B.3, BR-PRJ-05)
        public bool CanComment { get; set; }
        // Nhãn còn hiệu lực của công việc (FR-TSK-15)
        public List<LabelDTO> Labels { get; set; } = new();
        // Người giao, trưởng dự án, Admin gắn nhãn (FR-TSK-15); false khi dự án đã lưu trữ
        public bool CanManageLabels { get; set; }
    }

    // Một dòng của GET /tasks
    public class TaskListItemDTO
    {
        public string ETag { get; set; } = string.Empty;
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public int? ProjectId { get; set; }
        public string? ProjectName { get; set; }
        public TaskUserDTO Assignee { get; set; } = new();
        public DateOnly? DueDate { get; set; }
        public TaskPriority Priority { get; set; }
        public WorkTaskStatus Status { get; set; }
        public int Progress { get; set; }
        public bool IsOverdue { get; set; }
    }
}
