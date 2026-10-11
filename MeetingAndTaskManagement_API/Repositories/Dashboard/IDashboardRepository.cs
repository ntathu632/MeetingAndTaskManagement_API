using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Dashboard
{
    public interface IDashboardRepository
    {
        // BR-RPT-04: cuộc họp Đã lên lịch, Đang họp, Đã kết thúc bắt đầu trong [fromUtc, toUtc) mà người dùng tham dự với phản hồi khác Từ chối;
        // sớm nhất trước, kèm phòng và người tham dự là chính người dùng
        Task<List<Meeting>> GetMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc);

        // Công việc người dùng được giao, chưa Hoàn thành và chưa Hủy, có hạn chót trong [dueFrom, dueTo]; hạn chót gần nhất trước
        Task<(List<WorkTask> Items, int TotalItems)> GetOpenTasksDueAsync(int userId, DateOnly dueFrom, DateOnly dueTo, int maxItems);

        // Công việc người dùng được giao, chưa Hoàn thành và chưa Hủy, có hạn chót trước today; hạn chót cũ nhất trước
        Task<(List<WorkTask> Items, int TotalItems)> GetOverdueTasksAsync(int userId, DateOnly today, int maxItems);

        // Số công việc người dùng được giao theo trạng thái, trừ Đã hủy
        Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int userId);
    }
}
