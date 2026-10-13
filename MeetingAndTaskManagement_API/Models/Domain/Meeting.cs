using MeetingAndTaskManagement_API.Models.Domain.Interfaces;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Không xóa mềm: cuộc họp đã gửi lời mời chỉ hủy được, Nháp được xóa hẳn (BR-MTG-14)
    public class Meeting : IAuditableEntity
    {
        public int Id { get; set; }
        public bool IsRoomBooking { get; set; }
        public int? ExpectedAttendees { get; set; }
        // Lượt giữ phòng chờ hoàn tất thành cuộc họp: quá hạn này mà chưa hoàn tất thì tự hủy và nhả phòng (BR-MTG-22)
        public DateTime? HoldExpiresAt { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public MeetingType Type { get; set; }
        public int? RoomId { get; set; }
        public string? OnlineLink { get; set; }
        // Ban đầu = CreatedBy, chỉ đổi khi Admin chuyển giao quyền tổ chức (FR-USR-07)
        public int OrganizerId { get; set; }
        public int ChairId { get; set; }
        public int? SecretaryId { get; set; }
        // Cuộc họp thuộc dự án (không bắt buộc, BR-MTG-19)
        public int? ProjectId { get; set; }
        public bool IsPrivate { get; set; }
        public bool GuestsCanInviteOthers { get; set; } = true;
        public MeetingStatus Status { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string? CancelReason { get; set; }
        public DateTime? CancelledAt { get; set; }
        public int? CancelledBy { get; set; }
        public int? SeriesId { get; set; }
        // Giờ bắt đầu gốc theo quy tắc lặp; chỉ có khi thuộc chuỗi (BR-MTG-12, 13)
        public DateTime? OriginalStartTime { get; set; }

        public DateTime CreatedAt { get; set; }
        public int CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        // Chống ghi đè: trả ra API dưới dạng ETag (SRS 7.1 [RV])
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public Room? Room { get; set; }
        public AppUser Organizer { get; set; } = null!;
        public AppUser Chair { get; set; } = null!;
        public AppUser? Secretary { get; set; }
        public Project? Project { get; set; }
        public MeetingSeries? Series { get; set; }
        public ICollection<MeetingParticipant> Participants { get; set; } = new List<MeetingParticipant>();
        public ICollection<MeetingAgendaItem> AgendaItems { get; set; } = new List<MeetingAgendaItem>();
    }
}
