namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // GET /users (FR-USR-05). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class UserQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public string? Keyword { get; set; }
        public int? DepartmentId { get; set; }
        public string? Role { get; set; }
        public bool? IsActive { get; set; }
        // Chỉ Admin dùng: true = tài khoản còn mật khẩu tạm chưa đổi
        public bool? MustChangePassword { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
        // fullName | email | createdAt
        public string SortBy { get; set; } = "fullName";
        // asc | desc
        public string SortDir { get; set; } = "asc";
    }
}
