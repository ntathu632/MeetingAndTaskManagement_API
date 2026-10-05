namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // Các trường Member/Manager được xem trong danh bạ (SRS 3A): id, họ tên, email, chức danh, phòng ban, ảnh
    public class DepartmentMemberDTO
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Position { get; set; }
        public int? DepartmentId { get; set; }
        public bool HasAvatar { get; set; }
        // Chỉ Admin thấy người đã vô hiệu nên với Member/Manager luôn là true
        public bool IsActive { get; set; }
    }
}
