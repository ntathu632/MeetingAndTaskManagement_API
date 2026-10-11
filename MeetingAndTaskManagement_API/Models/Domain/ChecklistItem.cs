using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng ChecklistItems (SRS 7.3 bảng 19, BR-TSK-11). Xóa mục checklist là xóa cứng
    public class ChecklistItem : IAuditableEntity
    {
        public int Id { get; set; }
        public int TaskId { get; set; }
        public string Content { get; set; } = string.Empty;
        public bool IsDone { get; set; }
        // Thứ tự hiển thị; kiểu số thực để chèn giữa hai mục mà không phải đánh số lại
        public double SortOrder { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }

        public WorkTask Task { get; set; } = null!;
    }
}
