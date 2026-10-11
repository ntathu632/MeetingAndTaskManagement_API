using MeetingAndTaskManagement_API.Models.Domain.Interfaces;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Ghi chú / biên bản của cuộc họp: tối đa một bản ghi cho mỗi cuộc họp, khóa theo trạng thái cuộc họp (BR-MIN-01, 02)
    public class MeetingMinutes : IAuditableEntity
    {
        public int Id { get; set; }
        public int MeetingId { get; set; }
        // HTML đã làm sạch, tối đa 200.000 ký tự (BR-MIN-04)
        public string? Content { get; set; }
        public string? Conclusion { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        // Chống ghi đè: trả ra API dưới dạng ETag
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public Meeting Meeting { get; set; } = null!;
    }
}
