using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // Phản hồi của POST /meetings (SRS 8.3)
    public class MeetingCreatedDTO
    {
        public int Id { get; set; }
        public int? SeriesId { get; set; }
        public int OccurrenceCount { get; set; }
        public MeetingStatus Status { get; set; }
    }

    public class MeetingUserDTO
    {
        public int Id { get; set; }
        // Người đã vô hiệu kèm "(đã vô hiệu)", người đã ẩn danh hóa hiển thị "Người dùng đã xóa" (BR-GEN-03)
        public string FullName { get; set; } = string.Empty;
    }

    public class SuggestedRoomDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Capacity { get; set; }
    }

    // GET /meetings/{id} (FR-MTG-11)
    public class MeetingDTO
    {
        public int Id { get; set; }
        public bool IsRoomBooking { get; set; }
        public int? ExpectedAttendees { get; set; }
        // Có giá trị khi đây là lượt giữ phòng đang chờ hoàn tất cuộc họp (UTC)
        public DateTime? HoldExpiresAt { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public MeetingType Type { get; set; }
        public int? RoomId { get; set; }
        public string? RoomName { get; set; }
        public string? OnlineLink { get; set; }
        public MeetingUserDTO Organizer { get; set; } = new();
        public MeetingUserDTO Chair { get; set; } = new();
        public MeetingUserDTO? Secretary { get; set; }
        public int? ProjectId { get; set; }
        public string? ProjectName { get; set; }
        public bool IsPrivate { get; set; }
        public bool GuestsCanInviteOthers { get; set; }
        public MeetingStatus Status { get; set; }
        // "Quá giờ – chưa bắt đầu" hoặc "Đang họp – quá giờ" (BR-MTG-10); null khi không có
        public string? DisplayLabel { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string? CancelReason { get; set; }
        public DateTime? CancelledAt { get; set; }
        public int? SeriesId { get; set; }
        public DateTime? OriginalStartTime { get; set; }
        public List<MeetingParticipantDTO> Participants { get; set; } = new();
        public List<MeetingAgendaItemDTO> AgendaItems { get; set; } = new();

        // Các thao tác người đang xem được làm (xem MeetingActions)
        public List<string> AllowedActions { get; set; } = new();
    }

    public class MeetingParticipantDTO
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public bool IsRequired { get; set; }
        public ParticipantResponse Response { get; set; }
        public string? ResponseComment { get; set; }
        public Attendance Attendance { get; set; }
    }

    public class MeetingAgendaItemDTO
    {
        public int Id { get; set; }
        public double SortOrder { get; set; }
        public string Title { get; set; } = string.Empty;
        public int? PresenterId { get; set; }
        public string? PresenterName { get; set; }
        public bool IsDiscussed { get; set; }
    }

    // Một dòng của GET /meetings (FR-MTG-10)
    public class MeetingListItemDTO
    {
        public bool HasTimeConflict { get; set; }
        public bool CanRespond { get; set; }
        public bool IsRoomBooking { get; set; }
        public int? ExpectedAttendees { get; set; }
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public MeetingType Type { get; set; }
        public int? RoomId { get; set; }
        public string? RoomName { get; set; }
        public MeetingStatus Status { get; set; }
        // "Quá giờ – chưa bắt đầu" hoặc "Đang họp – quá giờ" (BR-MTG-10); null khi không có
        public string? DisplayLabel { get; set; }
        public bool IsPrivate { get; set; }
        public MeetingUserDTO Organizer { get; set; } = new();
        public int? SeriesId { get; set; }
        public int ParticipantCount { get; set; }
        // Phản hồi của chính người đang xem; null khi họ không phải người tham dự (ví dụ Admin xem tất cả)
        public ParticipantResponse? MyResponse { get; set; }
    }
}
