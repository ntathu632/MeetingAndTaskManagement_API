using MeetingAndTaskManagement_API.Models.Domain.Interfaces;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng Tasks (SRS 7.3 bảng 17). Đặt tên WorkTask vì Task trùng System.Threading.Tasks.Task
    public class WorkTask : IAuditableEntity, ISoftDeletable
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int? ProjectId { get; set; }
        // Cuộc họp nguồn: công việc được tạo trong cuộc họp này (BR-MIN-05)
        public int? MeetingId { get; set; }
        public int AssigneeId { get; set; }
        public int AssignerId { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? DueDate { get; set; }
        public TaskPriority Priority { get; set; } = TaskPriority.Medium;
        public WorkTaskStatus Status { get; set; } = WorkTaskStatus.Todo;
        public byte Progress { get; set; }
        public bool RequireApproval { get; set; }
        public DateTime? CompletedAt { get; set; }
        public string? CancelReason { get; set; }
        // Thứ tự trong cột Kanban, mặc định bằng Id (FR-TSK-17)
        public double SortOrder { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }
        // Chống ghi đè: trả ra API dưới dạng ETag (SRS 7.1 [RV])
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public Project? Project { get; set; }
        public Meeting? Meeting { get; set; }
        public AppUser Assignee { get; set; } = null!;
        public AppUser Assigner { get; set; } = null!;
        public ICollection<TaskHistory> Histories { get; set; } = new List<TaskHistory>();
        public ICollection<ChecklistItem> ChecklistItems { get; set; } = new List<ChecklistItem>();
        public ICollection<TaskWatcher> Watchers { get; set; } = new List<TaskWatcher>();
        public ICollection<TaskLabel> Labels { get; set; } = new List<TaskLabel>();
        public ICollection<TaskComment> Comments { get; set; } = new List<TaskComment>();
    }
}
