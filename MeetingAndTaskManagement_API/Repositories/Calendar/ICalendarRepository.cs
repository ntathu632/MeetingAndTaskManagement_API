using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Calendar
{
    public interface ICalendarRepository
    {
        // Cuộc họp trên lịch của một người (FR-CAL-01): Scheduled / InProgress / Closed mà họ tham dự với phản hồi ≠ Declined,
        // và cuộc họp Nháp của người tổ chức / chủ trì / thư ký, giao với [fromUtc, toUtc). Kèm phòng và dòng tham dự của chính người dùng
        Task<List<Meeting>> GetMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc);

        // Công việc được giao cho người dùng, có hạn chót trong [fromDate, toDate], chưa Done / Cancelled
        Task<List<WorkTask>> GetTasksDueAsync(int userId, DateOnly fromDate, DateOnly toDate);
    }
}
