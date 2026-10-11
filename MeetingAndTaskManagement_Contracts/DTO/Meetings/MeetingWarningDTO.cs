using System.Text.Json.Serialization;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // Cảnh báo mềm của BR-MTG-04: lưu được nếu người dùng xác nhận bỏ qua (ignoreWarnings = true)
    public static class MeetingWarningCodes
    {
        public const string ParticipantBusy = "PARTICIPANT_BUSY";
        public const string CapacityExceeded = "CAPACITY_EXCEEDED";
    }

    public class MeetingWarningDTO
    {
        public string Code { get; set; } = string.Empty;

        // PARTICIPANT_BUSY
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? UserId { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? FullName { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTime? ConflictStart { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTime? ConflictEnd { get; set; }

        // CAPACITY_EXCEEDED
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Capacity { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? ParticipantCount { get; set; }
    }

    // Phản hồi của POST /meetings/check (FR-MTG-05): kiểm tra trước, không lưu
    public class MeetingCheckResultDTO
    {
        public bool RoomConflict { get; set; }
        public List<MeetingWarningDTO> Warnings { get; set; } = new();
        public List<SuggestedRoomDTO> SuggestedRooms { get; set; } = new();
        // Ngày (yyyy-MM-dd, giờ Việt Nam) của các buổi trùng phòng khi kiểm tra chuỗi lặp
        public List<string> ConflictDates { get; set; } = new();
    }

    // Thân (không bắt buộc) của POST /meetings/{id}/publish
    public class PublishMeetingRequestDTO
    {
        public bool IgnoreWarnings { get; set; }
    }
}
