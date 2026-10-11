using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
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
                .Include(l => l.User)
                .ToListAsync();

            return (items, totalItems);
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
