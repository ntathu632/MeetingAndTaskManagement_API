using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    public class Room : IAuditableEntity, ISoftDeletable
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Location { get; set; }
        public int Capacity { get; set; }
        // Tên tệp ảnh phòng trong thư mục images/rooms của ứng dụng Web (ví dụ meeting-room-oval-table.webp); trống nếu chưa có ảnh
        public string? ImageFile { get; set; }
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        public bool IsDeleted { get; set; }

        public ICollection<RoomEquipment> RoomEquipments { get; set; } = new List<RoomEquipment>();
    }
}
