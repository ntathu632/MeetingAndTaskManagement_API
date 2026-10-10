using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Projects
{
    public enum ProjectSortField
    {
        Name,
        StartDate,
        EndDate
    }

    // Admin thấy mọi dự án; người khác chỉ thấy dự án mình là thành viên (SRS 3B.2)
    public record ProjectSearchCriteria(
        int UserId,
        bool IsAdmin,
        ProjectStatus? Status,
        bool Archived,
        string? Keyword,
        ProjectSortField SortBy,
        bool Descending,
        int Page,
        int PageSize);

    public record ProjectListRow(Project Project, int MemberCount);

    public interface IProjectRepository
    {
        Task<(List<ProjectListRow> Items, int TotalItems)> SearchAsync(ProjectSearchCriteria criteria);
        // Kèm người sở hữu và thành viên (và người dùng)
        Task<Project?> GetByIdAsync(int id);
        // Có theo dõi thay đổi, kèm thành viên (và người dùng)
        Task<Project?> GetTrackedByIdAsync(int id);
        Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids);
        void Add(Project project);
        void RemoveMember(ProjectMember member);
        Task SaveChangesAsync();
    }
}
