using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.System
{
    public class SQLActivityLogRepository : IActivityLogRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLActivityLogRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<(List<ActivityLog> Items, int TotalItems)> SearchAsync(ActivityLogSearchCriteria criteria)
        {
            var query = _dbContext.ActivityLogs.AsNoTracking().AsQueryable();

            if (criteria.UserId != null)
            {
                query = query.Where(l => l.UserId == criteria.UserId);
            }
            if (criteria.DepartmentId != null)
            {
                // 0: người không thuộc phòng ban nào (chỉ Quản trị viên mới không có phòng ban)
                var departmentId = criteria.DepartmentId == 0 ? (int?)null : criteria.DepartmentId;
                query = query.Where(l => l.User != null && l.User.DepartmentId == departmentId);
            }
            if (!string.IsNullOrEmpty(criteria.Search))
            {
                var search = criteria.Search;
                query = query.Where(l => l.User != null && !l.User.IsAnonymized
                    && (l.User.FullName.Contains(search) || (l.User.Email != null && l.User.Email.Contains(search))));
            }
            if (!string.IsNullOrEmpty(criteria.Action))
            {
                query = query.Where(l => l.Action == criteria.Action);
            }
            if (criteria.AdminOverride != null)
            {
                query = query.Where(l => l.IsAdminOverride == criteria.AdminOverride);
            }
            if (criteria.From != null)
            {
                query = query.Where(l => l.CreatedAt >= criteria.From);
            }
            if (criteria.To != null)
            {
                query = query.Where(l => l.CreatedAt < criteria.To);
            }

            var totalItems = await query.CountAsync();
            var items = await query
                .OrderByDescending(l => l.CreatedAt)
                .ThenByDescending(l => l.Id)
                .Skip((criteria.Page - 1) * criteria.PageSize)
                .Take(criteria.PageSize)
                .Include(l => l.User).ThenInclude(u => u!.Department)
                .ToListAsync();

            return (items, totalItems);
        }

        public async Task<(List<UserActivitySummary> Items, int TotalItems)> GetUserSummariesAsync(int page, int pageSize)
        {
            var users = _dbContext.Users.AsNoTracking().Where(u => !u.IsAnonymized);
            var totalItems = await users.CountAsync();

            var rows = await users
                .Select(u => new
                {
                    User = u,
                    DepartmentName = u.Department == null ? null : u.Department.Name,
                    TotalActions = _dbContext.ActivityLogs.Count(l => l.UserId == u.Id),
                    LastActionAt = _dbContext.ActivityLogs.Where(l => l.UserId == u.Id).Max(l => (DateTime?)l.CreatedAt),
                    LastAction = _dbContext.ActivityLogs.Where(l => l.UserId == u.Id)
                        .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
                        .Select(l => l.Action).FirstOrDefault()
                })
                .OrderByDescending(r => r.LastActionAt)
                .ThenBy(r => r.User.FullName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (rows.Select(r => new UserActivitySummary(r.User, r.DepartmentName, r.TotalActions, r.LastAction, r.LastActionAt)).ToList(), totalItems);
        }

        public async Task<List<ActivityDailyCount>> GetDailyCountsAsync(DateTime fromUtc, DateTime toUtc)
        {
            return await _dbContext.ActivityLogs.AsNoTracking()
                .Where(l => l.CreatedAt >= fromUtc && l.CreatedAt < toUtc)
                .GroupBy(l => l.CreatedAt.AddHours(7).Date)
                .Select(g => new ActivityDailyCount(
                    g.Key,
                    g.Count(),
                    g.Count(l => l.Action == ActivityActions.Login),
                    g.Count(l => l.Action == ActivityActions.LoginFailed)))
                .ToListAsync();
        }

        public void Add(ActivityLog log)
        {
            _dbContext.ActivityLogs.Add(log);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
