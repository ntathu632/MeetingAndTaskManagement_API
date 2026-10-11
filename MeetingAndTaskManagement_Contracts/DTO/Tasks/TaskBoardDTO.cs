using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // GET /tasks/board (FR-TSK-07). Không có ProjectId: bảng "việc của tôi"
    public class TaskBoardDTO
    {
        // NFR-PERF-03: mỗi cột trả tối đa 100 thẻ
        public const int MaxCardsPerColumn = 100;

        public int? ProjectId { get; set; }
        public string? ProjectName { get; set; }
        // Bốn cột theo thứ tự Cần làm, Đang làm, Chờ duyệt, Hoàn thành; công việc Đã hủy không hiện (bảng 6.14)
        public List<TaskBoardColumnDTO> Columns { get; set; } = new();
    }

    public class TaskBoardColumnDTO
    {
        public WorkTaskStatus Status { get; set; }
        // Tổng số công việc của cột; Tasks chỉ chứa tối đa MaxCardsPerColumn thẻ đứng đầu
        public int TotalItems { get; set; }
        public List<TaskBoardCardDTO> Tasks { get; set; } = new();
    }

    public class TaskBoardCardDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public TaskUserDTO Assignee { get; set; } = new();
        public DateOnly? DueDate { get; set; }
        public TaskPriority Priority { get; set; }
        public int Progress { get; set; }
        public bool IsOverdue { get; set; }
        public bool RequireApproval { get; set; }
        public bool CanReview { get; set; }
        // Các cột người xem được kéo thẻ sang (SRS 9.1)
        public List<WorkTaskStatus> AllowedTransitions { get; set; } = new();
        // Gửi lại trong If-Match khi kéo thẻ sang cột khác (SRS 8.1)
        public string ETag { get; set; } = string.Empty;
    }
}
