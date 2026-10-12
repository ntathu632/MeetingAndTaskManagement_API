using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // GET /tasks (FR-TSK-08). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100.
    // Chưa có: phạm vi watching, lọc theo nhãn, pendingMyReview (làm cùng người theo dõi, nhãn, duyệt)
    public class TaskQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public TaskListScope Scope { get; set; } = TaskListScope.Mine;
        // Bắt buộc khi Scope = Project
        public int? ProjectId { get; set; }
        // Bắt buộc khi Scope = Meeting
        public int? MeetingId { get; set; }
        public WorkTaskStatus? Status { get; set; }
        public bool? Completed { get; set; }
        public TaskPriority? Priority { get; set; }
        // Hạn chót trong khoảng, gồm cả hai ngày (theo giờ Việt Nam, BR-GEN-01)
        public DateOnly? DueFrom { get; set; }
        public DateOnly? DueTo { get; set; }
        // true: chỉ việc quá hạn (BR-TSK-05)
        public bool? Overdue { get; set; }
        // true: chỉ việc không có hạn chót
        public bool? NoDueDate { get; set; }
        public string? Keyword { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
        // dueDate | priority | createdAt | title
        public string SortBy { get; set; } = "dueDate";
        // asc | desc
        public string SortDir { get; set; } = "asc";
    }
}
