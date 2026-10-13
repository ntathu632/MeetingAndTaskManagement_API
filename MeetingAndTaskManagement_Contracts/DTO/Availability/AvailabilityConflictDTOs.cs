namespace MeetingAndTaskManagement_Contracts.DTO.Availability
{
    // GET /availability/conflicts (BR-MTG-04a): người nào đang có cuộc họp khác giao với khung giờ; cùng định nghĩa "bận" với quy tắc chặn khi lưu cuộc họp
    public class ConflictQueryDTO
    {
        public const int MaxUsers = 200;
        public const int MaxHours = 24;
        // Danh sách id cách nhau bởi dấu phẩy, ví dụ 1,2,3
        public string? UserIds { get; set; }
        public DateTimeOffset? Start { get; set; }
        public DateTimeOffset? End { get; set; }
        // Bỏ qua chính cuộc họp (hoặc lượt đặt phòng) đang sửa
        public int? ExcludeMeetingId { get; set; }
    }

    // Chỉ trả khoảng giờ bận, không trả tiêu đề (như GET /availability)
    public class UserConflictDTO
    {
        public int UserId { get; set; }
        public DateTime ConflictStart { get; set; }
        public DateTime ConflictEnd { get; set; }
    }
}
