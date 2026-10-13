using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Calendar
{
    public class SQLCalendarRepository : ICalendarRepository
    {
        // Trạng thái hiện trên lịch.
        private static readonly MeetingStatus[] ScheduleStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed };

        private readonly AppDbContext _dbContext;

        public SQLCalendarRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Cuộc họp trên lịch của tôi: giao với khoảng thời gian và tôi đã nhận lời. Include có Where để chỉ nạp dòng tham dự của chính tôi, không nạp cả danh sách.
        public Task<List<Meeting>> GetMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Include(m => m.Room)
                .Include(m => m.Participants.Where(p => p.UserId == userId))
                .Where(m => m.StartTime < toUtc && fromUtc < m.EndTime
                    && ScheduleStatuses.Contains(m.Status)
                    && m.Participants.Any(p => p.UserId == userId && p.Response == ParticipantResponse.Accepted))
                .OrderBy(m => m.StartTime).ThenBy(m => m.Id)
                .ToListAsync();
        }

        // Việc được giao cho tôi có hạn chót trong khoảng ngày, chưa xong, hiển thị như sự kiện cả ngày.
        public Task<List<WorkTask>> GetTasksDueAsync(int userId, DateOnly fromDate, DateOnly toDate)
        {
            return _dbContext.Tasks.AsNoTracking()
                .Where(t => t.AssigneeId == userId
                    && t.DueDate != null && t.DueDate >= fromDate && t.DueDate <= toDate
                    && t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled)
                .OrderBy(t => t.DueDate).ThenBy(t => t.Id)
                .ToListAsync();
        }
    }
}
