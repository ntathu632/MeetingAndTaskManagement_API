using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // BR-MTG-20
    public class MeetingAgendaItem : IAuditableEntity
    {
        public int Id { get; set; }
        public int MeetingId { get; set; }
        // Thứ tự hiển thị; kiểu số thực để chèn giữa hai mục mà không phải đánh số lại
        public double SortOrder { get; set; }
        public string Title { get; set; } = string.Empty;
        // Phải là người tham dự của cuộc họp
        public int? PresenterId { get; set; }
        public bool IsDiscussed { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }

        public Meeting Meeting { get; set; } = null!;
        public AppUser? Presenter { get; set; }
    }
}
