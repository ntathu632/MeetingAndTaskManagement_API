using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Meetings
{
    public record LinkableTask(int Id, string Title, WorkTaskStatus Status, TaskPriority Priority, int AssigneeId, string AssigneeName, DateOnly? DueDate, int? MeetingId);

    // Đọc một công việc mà người dùng xem được (BR-TSK-06) để liên kết vào cuộc họp (BR-MIN-06); quy tắc xem do TaskService quyết định
    public interface ILinkableTaskReader
    {
        // null khi công việc không tồn tại hoặc người dùng không xem được
        Task<LinkableTask?> FindViewableAsync(int taskId, int userId, bool isAdmin);
    }
}
