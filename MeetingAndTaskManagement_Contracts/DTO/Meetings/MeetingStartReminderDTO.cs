namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // GET /meetings/my-start: cuộc họp sắp tới giờ (trước 15 phút) mà người dùng có quyền bắt đầu, để thẻ nhắc nhắc mở họp (BR-MTG-23)
    public class MeetingStartReminderDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public string? RoomName { get; set; }
        // Quá thời điểm này mà chưa ai bắt đầu thì cuộc họp bị tự hủy
        public DateTime CancelAt { get; set; }
    }
}
