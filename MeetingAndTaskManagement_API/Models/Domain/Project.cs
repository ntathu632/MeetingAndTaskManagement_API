using MeetingAndTaskManagement_API.Models.Domain.Interfaces;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Không xóa: dự án chỉ lưu trữ (BR-GEN-02, BR-PRJ-05)
    public class Project : IAuditableEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public ProjectStatus Status { get; set; } = ProjectStatus.Planning;
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public int OwnerId { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        // Chống ghi đè: trả ra API dưới dạng ETag (SRS 7.1 [RV])
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public AppUser Owner { get; set; } = null!;
        public ICollection<ProjectMember> Members { get; set; } = new List<ProjectMember>();
    }
}
