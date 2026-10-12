namespace MeetingAndTaskManagement_Contracts.DTO.System
{
    // Một dòng của GET /admin/activity-logs/users: tóm tắt hoạt động của từng người dùng (FR-SYS-01)
    public class ActivityLogUserSummaryDTO
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Position { get; set; }
        public string? DepartmentName { get; set; }
        public bool IsActive { get; set; }
        public int TotalActions { get; set; }
        // Null khi người dùng chưa có hoạt động nào
        public string? LastAction { get; set; }
        public DateTime? LastActionAt { get; set; }
    }
}
