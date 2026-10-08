using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    public class MeetingParticipant
    {
        public int MeetingId { get; set; }
        public int UserId { get; set; }
        // Người được mời thêm bởi người tham dự luôn không bắt buộc (BR-MTG-17)
        public bool IsRequired { get; set; }
        public ParticipantResponse Response { get; set; } = ParticipantResponse.Pending;
        public string? ResponseComment { get; set; }
        public DateTime? RespondedAt { get; set; }
        public Attendance Attendance { get; set; } = Attendance.Unknown;
        // Người đã thêm người này vào cuộc họp
        public int InvitedBy { get; set; }
        public DateTime InvitedAt { get; set; }

        public Meeting Meeting { get; set; } = null!;
        public AppUser User { get; set; } = null!;
    }
}
