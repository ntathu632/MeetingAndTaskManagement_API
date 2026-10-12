namespace MeetingAndTaskManagement_Contracts.DTO.System
{
    // Một dòng của GET /admin/activity-logs (FR-SYS-01)
    public class ActivityLogDTO
    {
        public long Id { get; set; }
        public int? UserId { get; set; }
        // Null khi không có người thực hiện (đăng nhập sai bằng email không tồn tại)
        public string? UserName { get; set; }
        // Phòng ban của người thực hiện, để phân biệt người trùng tên; null khi không có phòng ban hoặc đã ẩn danh
        public string? UserDepartment { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? EntityType { get; set; }
        public int? EntityId { get; set; }
        public bool IsAdminOverride { get; set; }
        public string? Detail { get; set; }
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
