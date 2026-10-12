using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Labels;
using MeetingAndTaskManagement_Contracts.DTO.Tasks;

namespace MeetingAndTaskManagement_API.Services.Tasks
{
    // ETag là giá trị RowVersion của công việc, đã bọc dấu nháy kép (SRS 8.1)
    public record TaskGetResult(TaskDTO Task, string ETag);

    public interface ITaskService
    {
        Task<PagedResultDTO<TaskListItemDTO>> GetListAsync(int userId, bool isAdmin, TaskQueryDTO query);
        Task<TaskGetResult> GetAsync(int id, int userId, bool isAdmin);
        Task<TaskGetResult> SetCompletionAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, bool completed);
        Task<TaskGetResult> CreateAsync(int userId, bool isAdmin, SaveTaskRequestDTO request);
        Task<TaskGetResult> UpdateAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, SaveTaskRequestDTO request);
        Task<TaskGetResult> ChangeStatusAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, ChangeTaskStatusRequestDTO request);
        Task<TaskGetResult> ReviewAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, ReviewTaskRequestDTO request);
        Task<TaskGetResult> UpdateProgressAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion, UpdateTaskProgressRequestDTO request);
        Task<PagedResultDTO<TaskHistoryDTO>> GetHistoryAsync(int id, int userId, bool isAdmin, int page, int pageSize);
        // Quyền tải tệp lên, xóa mọi tệp của công việc; null khi công việc không tồn tại hoặc người dùng không xem được (FR-TSK-13, SRS 3B.3)
        Task<(bool CanUpload, bool CanDeleteAny)?> GetAttachmentAccessAsync(int taskId, int userId, bool isAdmin);
        Task<PagedResultDTO<TaskCommentDTO>> GetCommentsAsync(int taskId, int userId, bool isAdmin, int page, int pageSize);
        Task<TaskCommentDTO> AddCommentAsync(int taskId, int userId, bool isAdmin, SaveTaskCommentRequestDTO request);
        Task<TaskCommentDTO> UpdateCommentAsync(int taskId, int commentId, int userId, bool isAdmin, SaveTaskCommentRequestDTO request);
        Task DeleteCommentAsync(int taskId, int commentId, int userId, bool isAdmin);
        Task<List<TaskWatcherDTO>> GetWatchersAsync(int taskId, int userId, bool isAdmin);
        // Created = true khi người theo dõi vừa được thêm; false khi đã theo dõi từ trước (không đổi gì)
        Task<(TaskWatcherDTO Watcher, bool Created)> AddWatcherAsync(int taskId, int userId, bool isAdmin, AddTaskWatcherRequestDTO request);
        Task RemoveWatcherAsync(int taskId, int watcherUserId, int userId, bool isAdmin);
        Task<List<LabelDTO>> SetLabelsAsync(int taskId, int userId, bool isAdmin, SetTaskLabelsRequestDTO request);
        Task<List<ChecklistItemDTO>> GetChecklistAsync(int taskId, int userId, bool isAdmin);
        Task<ChecklistItemDTO> AddChecklistItemAsync(int taskId, int userId, bool isAdmin, AddChecklistItemRequestDTO request);
        Task<ChecklistItemDTO> UpdateChecklistItemAsync(int taskId, int itemId, int userId, bool isAdmin, UpdateChecklistItemRequestDTO request);
        Task DeleteChecklistItemAsync(int taskId, int itemId, int userId, bool isAdmin);
        Task<TaskBoardDTO> GetBoardAsync(int userId, bool isAdmin, int? projectId);
        Task<TaskGetResult> MoveAsync(int id, int userId, bool isAdmin, MoveTaskRequestDTO request);
        Task DeleteAsync(int id, int userId, bool isAdmin, byte[] expectedRowVersion);
    }
}
