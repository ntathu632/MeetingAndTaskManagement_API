using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public enum UserSortField
    {
        FullName,
        Email,
        CreatedAt
    }

    public record UserSearchCriteria(
        string? Keyword,
        int? DepartmentId,
        string? Role,
        bool? IsActive,
        UserSortField SortBy,
        bool Descending,
        int Page,
        int PageSize,
        bool? MustChangePassword = null);

    public record UserWithRole(AppUser User, string Role);

    public interface IUserRepository
    {
        // Tìm và phân trang người dùng.
        Task<(List<UserWithRole> Items, int TotalItems)> SearchAsync(UserSearchCriteria criteria);
        // Một người dùng kèm vai trò, null nếu không có.
        Task<UserWithRole?> GetByIdAsync(int id);
        // BR-PRJ-03: tên các dự án chưa lưu trữ mà người này là trưởng dự án đang hoạt động duy nhất
        Task<List<string>> GetProjectNamesWhereSoleActiveLeadAsync(int userId);
    }
}
