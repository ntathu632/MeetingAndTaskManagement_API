namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // GET /meetings/my-start: cuộc họp sắp tới giờ (trước 15 phút) mà người dùng tham dự (đã nhận lời, chưa trả lời hoặc chưa chắc; người từ chối thì không),
    // để thẻ nhắc nổi báo. Người tổ chức, chủ trì, thư ký thấy nút mở họp để bắt đầu (BR-MTG-23)
    public class MeetingStartReminderDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public string? RoomName { get; set; }
        // Người dùng được bắt đầu cuộc họp này (người tổ chức, chủ trì, thư ký); người tham dự thường chỉ được nhắc
        public bool CanStart { get; set; }
        // Quá thời điểm này mà chưa ai bắt đầu thì cuộc họp bị tự hủy
        public DateTime CancelAt { get; set; }
    }
}
