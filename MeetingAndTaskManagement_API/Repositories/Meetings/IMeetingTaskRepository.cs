using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Meetings
{
    public interface IMeetingTaskRepository
    {
        // Kèm công việc và người được giao; theo thời điểm liên kết. Công việc đã xóa mềm không có trong kết quả
        Task<List<MeetingTask>> ListAsync(int meetingId);
        Task<MeetingTask?> FindLinkAsync(int meetingId, int taskId);
        Task<AppUser?> GetUserAsync(int userId);
        Task<Project?> GetProjectAsync(int projectId);
        Task<bool> IsProjectMemberAsync(int projectId, int userId);
        void AddTask(WorkTask task);
        void AddLink(MeetingTask link);
        void RemoveLink(MeetingTask link);
        Task SaveChangesAsync();
    }
}
