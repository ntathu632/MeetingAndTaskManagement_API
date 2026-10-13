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
        int PageSize,
        bool? Completed = null);

    // Một cột của bảng Kanban. Không có ProjectId: công việc người dùng được giao
    public record TaskBoardCriteria(
        int UserId,
        bool IsAdmin,
        IReadOnlyCollection<int> ManagedDepartmentIds,
        int? ProjectId,
        WorkTaskStatus Status,
        int MaxCards);

    public interface ITaskRepository
    {
        // Xếp theo SortOrder; kèm người được giao và dự án (và thành viên)
        Task<(List<WorkTask> Items, int TotalItems)> GetBoardColumnAsync(TaskBoardCriteria criteria);
        // SortOrder nhỏ nhất của cột, không tính công việc excludedTaskId; null khi cột không còn công việc nào khác
        Task<double?> GetFirstSortOrderAsync(WorkTaskStatus status, int excludedTaskId);
        // SortOrder nhỏ nhất lớn hơn sortOrder trong cột, không tính công việc excludedTaskId
        Task<double?> GetNextSortOrderAsync(WorkTaskStatus status, double sortOrder, int excludedTaskId);
        // Kèm người được giao và dự án
        Task<(List<WorkTask> Items, int TotalItems)> SearchAsync(TaskSearchCriteria criteria);
        // Kèm dự án (và thành viên), người giao, người được giao, người theo dõi
        Task<WorkTask?> GetByIdAsync(int id);
        // Như GetByIdAsync nhưng có theo dõi thay đổi
        Task<WorkTask?> GetTrackedByIdAsync(int id);
        // Mới nhất trước; kèm người thực hiện
        Task<(List<TaskHistory> Items, int TotalItems)> GetHistoriesAsync(int taskId, int page, int pageSize);
        // Lấy nhiều người dùng một lần, tránh gọi lặp từng người
        Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> ids);
        // Kèm thành viên
        Task<List<Project>> GetProjectsAsync(IReadOnlyCollection<int> ids);
        // Cũ nhất trước; kèm người viết, người được nhắc tên
        Task<(List<TaskComment> Items, int TotalItems)> GetCommentsAsync(int taskId, int page, int pageSize);
        // Có theo dõi thay đổi, kèm người được nhắc tên; null khi bình luận không thuộc công việc hoặc đã xóa
        Task<TaskComment?> GetCommentAsync(int taskId, int commentId);
        // Thêm bình luận vào công việc
        void AddComment(TaskComment comment);
        // Trong số các id, những người có vai trò hệ thống Admin
        Task<HashSet<int>> GetAdminUserIdsAsync(IReadOnlyCollection<int> userIds);
        // Có theo dõi thay đổi; null khi người dùng không theo dõi công việc
        Task<TaskWatcher?> GetWatcherAsync(int taskId, int userId);
        // Bật theo dõi công việc cho người dùng
        void AddWatcher(TaskWatcher watcher);
        // Bỏ theo dõi
        void RemoveWatcher(TaskWatcher watcher);
        // Các nhãn còn hiệu lực (chưa xóa mềm) trong số các id; có theo dõi thay đổi
        Task<List<Label>> GetLabelsAsync(IReadOnlyCollection<int> ids);
        // Gỡ nhãn khỏi công việc, không xóa nhãn
        void RemoveLabel(TaskLabel label);
        // Theo thứ tự hiển thị
        Task<List<ChecklistItem>> GetChecklistAsync(int taskId);
        // Có theo dõi thay đổi; null khi mục không thuộc công việc
        Task<ChecklistItem?> GetChecklistItemAsync(int taskId, int itemId);
        // Thêm mục vào checklist của công việc
        void AddChecklistItem(ChecklistItem item);
        // Xóa mục checklist
        void RemoveChecklistItem(ChecklistItem item);
        // Một người dùng theo Id, không theo dõi thay đổi
        Task<AppUser?> GetUserAsync(int id);
        // Kèm thành viên
        Task<Project?> GetProjectAsync(int id);
        // Kiểm tra người dùng có tham dự cuộc họp, để cho phép tạo việc gắn với cuộc họp
        Task<bool> IsMeetingParticipantAsync(int meetingId, int userId);
        // Thêm công việc mới
        void Add(WorkTask task);
        // Ghi một dòng lịch sử thay đổi (ai đổi trường nào, từ gì sang gì)
        void AddHistory(TaskHistory history);
        Task SaveChangesAsync();
    }
}
