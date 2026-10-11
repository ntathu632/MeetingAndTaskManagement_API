using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // Một dòng của GET /tasks/{id}/history (FR-TSK-14, BR-TSK-09)
    public class TaskHistoryDTO
    {
        public int Id { get; set; }
        public TaskHistoryField Field { get; set; }
        // Giá trị thô: id với AssigneeId, ProjectId; tên enum với Status, Priority; yyyy-MM-dd với ngày
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        // Tên người hoặc tên dự án ứng với giá trị thô; chỉ có khi Field là AssigneeId hoặc ProjectId
        public string? OldName { get; set; }
        public string? NewName { get; set; }
        // Lý do trả lại, hủy, mở lại
        public string? Note { get; set; }
        public DateTime ChangedAt { get; set; }
        public TaskUserDTO User { get; set; } = new();
    }
}
