using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Dashboard
{
    public interface ITaskDashboardRepository
    {
        // Công việc người dùng được giao, chưa Hoàn thành và chưa Hủy, có hạn chót trong [dueFrom, dueTo]; hạn chót gần nhất trước
        Task<(List<WorkTask> Items, int TotalItems)> GetOpenTasksDueAsync(int userId, DateOnly dueFrom, DateOnly dueTo, int maxItems);

        // Công việc người dùng được giao, chưa Hoàn thành và chưa Hủy, có hạn chót trước today; hạn chót cũ nhất trước
        Task<(List<WorkTask> Items, int TotalItems)> GetOverdueTasksAsync(int userId, DateOnly today, int maxItems);

        // Số công việc người dùng được giao theo trạng thái, trừ Đã hủy
        Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int userId);
    }
}
