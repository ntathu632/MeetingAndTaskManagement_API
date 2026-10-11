namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Chỉ thêm, không sửa, không xóa qua giao diện; dọn sau 180 ngày (FR-SYS-01, BR-SYS-01)
    public class ActivityLog
    {
        public long Id { get; set; }
        // Null khi đăng nhập sai bằng email không tồn tại
        public int? UserId { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? EntityType { get; set; }
        public int? EntityId { get; set; }
        public bool IsAdminOverride { get; set; }
        public string? Detail { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }

        public AppUser? User { get; set; }
    }
}
