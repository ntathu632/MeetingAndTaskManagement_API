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
        // Tìm và phân trang danh sách dự án theo quyền xem của người gọi.
        Task<(List<ProjectListRow> Items, int TotalItems)> SearchAsync(ProjectSearchCriteria criteria);
        // Kèm người sở hữu và thành viên (và người dùng)
        Task<Project?> GetByIdAsync(int id);
        // Có theo dõi thay đổi, kèm thành viên (và người dùng)
        Task<Project?> GetTrackedByIdAsync(int id);
        // Người dùng theo danh sách id (khi thêm thành viên).
        Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids);
        // BR-PRJ-03: người này còn công việc chưa Done, Cancelled trong dự án với vai trò người được giao
        Task<bool> HasOpenTasksAssignedToAsync(int projectId, int userId);
        // BR-PRJ-04: số công việc của dự án theo trạng thái; trạng thái không có công việc thì không có trong kết quả
        Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int projectId);
        void Add(Project project);
        // Bỏ thành viên khỏi dự án.
        void RemoveMember(ProjectMember member);
        Task SaveChangesAsync();
    }
}
