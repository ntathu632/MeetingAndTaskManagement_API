using MeetingAndTaskManagement_API.Data;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public class SQLCleanupRepository : ICleanupRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLCleanupRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<int> DeleteNotificationsBeforeAsync(DateTime createdBeforeUtc)
        {
            return _dbContext.Notifications.Where(n => n.CreatedAt < createdBeforeUtc).ExecuteDeleteAsync();
        }

        public Task<int> DeleteActivityLogsBeforeAsync(DateTime createdBeforeUtc)
        {
            return _dbContext.ActivityLogs.Where(l => l.CreatedAt < createdBeforeUtc).ExecuteDeleteAsync();
        }

        public Task<int> DeleteRefreshTokensExpiredBeforeAsync(DateTime expiredBeforeUtc)
        {
            return _dbContext.RefreshTokens.Where(t => t.ExpiresAt < expiredBeforeUtc).ExecuteDeleteAsync();
        }
    }
}
