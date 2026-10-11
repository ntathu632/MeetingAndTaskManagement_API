using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Dashboard
{
    public class SQLDashboardRepository : IDashboardRepository
    {
        private static readonly MeetingStatus[] ScheduleStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed };

        private readonly AppDbContext _dbContext;

        public SQLDashboardRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<List<Meeting>> GetMeetingsAsync(int userId, DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Include(m => m.Room)
                .Include(m => m.Participants.Where(p => p.UserId == userId))
                .Where(m => ScheduleStatuses.Contains(m.Status)
                    && m.StartTime >= fromUtc && m.StartTime < toUtc
                    && m.Participants.Any(p => p.UserId == userId && p.Response != ParticipantResponse.Declined))
                .OrderBy(m => m.StartTime).ThenBy(m => m.Id)
                .ToListAsync();
        }

        public async Task<(List<WorkTask> Items, int TotalItems)> GetOpenTasksDueAsync(int userId, DateOnly dueFrom, DateOnly dueTo, int maxItems)
        {
            var query = OpenTasks(userId).Where(t => t.DueDate >= dueFrom && t.DueDate <= dueTo);
            return (await Take(query.OrderBy(t => t.DueDate), maxItems), await query.CountAsync());
        }

        public async Task<(List<WorkTask> Items, int TotalItems)> GetOverdueTasksAsync(int userId, DateOnly today, int maxItems)
        {
            var query = OpenTasks(userId).Where(t => t.DueDate < today);
            return (await Take(query.OrderBy(t => t.DueDate), maxItems), await query.CountAsync());
        }

        public async Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int userId)
        {
            return await _dbContext.Tasks.AsNoTracking()
                .Where(t => t.AssigneeId == userId && t.Status != WorkTaskStatus.Cancelled)
                .GroupBy(t => t.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);
        }

        // Công việc chưa xong có hạn chót; công việc không có hạn chót không bao giờ quá hạn (BR-TSK-04, BR-TSK-05)
        private IQueryable<WorkTask> OpenTasks(int userId)
        {
            return _dbContext.Tasks.AsNoTracking()
                .Where(t => t.AssigneeId == userId
                    && t.DueDate != null
                    && t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled);
        }

        private static Task<List<WorkTask>> Take(IOrderedQueryable<WorkTask> query, int maxItems)
        {
            return query.ThenBy(t => t.Id).Take(maxItems).Include(t => t.Project).ToListAsync();
        }
    }
}
