using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng Labels (SRS 7.3 bảng 23): từ khóa có màu gắn vào công việc, xóa mềm
    public class Label : IAuditableEntity, ISoftDeletable
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        // Dạng #RRGGBB
        public string Color { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }
    }
}
