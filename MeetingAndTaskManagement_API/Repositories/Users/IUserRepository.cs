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
        int PageSize);

    public record UserWithRole(AppUser User, string Role);

    public interface IUserRepository
    {
        Task<(List<UserWithRole> Items, int TotalItems)> SearchAsync(UserSearchCriteria criteria);
        Task<UserWithRole?> GetByIdAsync(int id);
    }
}
