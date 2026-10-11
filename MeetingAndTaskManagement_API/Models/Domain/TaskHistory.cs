using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Một thay đổi thuộc tính của công việc (BR-TSK-09); chỉ thêm, không sửa
    public class TaskHistory
    {
        public int Id { get; set; }
        public int TaskId { get; set; }
        // Người thực hiện thay đổi
        public int UserId { get; set; }
        public TaskHistoryField Field { get; set; }
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        // Lý do: trả lại, hủy, mở lại
        public string? Note { get; set; }
        public DateTime ChangedAt { get; set; }

        public WorkTask Task { get; set; } = null!;
        public AppUser User { get; set; } = null!;
    }
}
