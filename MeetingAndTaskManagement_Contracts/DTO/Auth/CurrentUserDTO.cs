namespace MeetingAndTaskManagement_Contracts.DTO.Auth
{
    // FR-AUTH-10: MVC dùng để dựng menu theo vai trò
    public class CurrentUserDTO
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public List<int> ManagedDepartmentIds { get; set; } = new();
        public bool MustChangePassword { get; set; }
        public DateTime? SessionExpiresAt { get; set; }
    }
}
