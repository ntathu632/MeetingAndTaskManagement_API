namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // GET /meetings/my-hold (BR-MTG-22): lượt giữ phòng còn hạn của người đang đăng nhập, để nhắc hoàn tất cuộc họp
    public class MeetingHoldDTO
    {
        public int Id { get; set; }
        public int? RoomId { get; set; }
        public string? RoomName { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public DateTime HoldExpiresAt { get; set; }
    }
}
