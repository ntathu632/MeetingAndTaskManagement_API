using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Tasks
{
    public enum TaskSortField
    {
        DueDate,
        Priority,
        CreatedAt,
        Title
    }

    // Chỉ trả công việc người dùng xem được (BR-TSK-06). ManagedDepartmentIds: các phòng ban người dùng quản lý (gồm phòng ban con)
    public record TaskSearchCriteria(
        int UserId,
        bool IsAdmin,
        IReadOnlyCollection<int> ManagedDepartmentIds,
        TaskListScope Scope,
        int? ProjectId,
        int? MeetingId,
        WorkTaskStatus? Status,
        TaskPriority? Priority,
        DateOnly? DueFrom,
        DateOnly? DueTo,
        bool? Overdue,
        bool? NoDueDate,
        string? Keyword,
        DateOnly Today,
        TaskSortField SortBy,
        bool Descending,
        int Page,
        int PageSize);

    public interface ITaskRepository
    {
        // Kèm người được giao và dự án
        Task<(List<WorkTask> Items, int TotalItems)> SearchAsync(TaskSearchCriteria criteria);
        // Kèm dự án (và thành viên), người giao, người được giao
        Task<WorkTask?> GetByIdAsync(int id);
        // Như GetByIdAsync nhưng có theo dõi thay đổi
        Task<WorkTask?> GetTrackedByIdAsync(int id);
        Task<AppUser?> GetUserAsync(int id);
        // Kèm thành viên
        Task<Project?> GetProjectAsync(int id);
        Task<bool> IsMeetingParticipantAsync(int meetingId, int userId);
        void Add(WorkTask task);
        void AddHistory(TaskHistory history);
        Task SaveChangesAsync();
    }
}
