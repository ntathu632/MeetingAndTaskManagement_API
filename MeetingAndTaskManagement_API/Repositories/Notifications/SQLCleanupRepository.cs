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

        // Xóa thông báo cũ hơn mốc thời gian, bằng một câu DELETE (ExecuteDelete). Trả về số dòng đã xóa.
        public Task<int> DeleteNotificationsBeforeAsync(DateTime createdBeforeUtc)
        {
            return _dbContext.Notifications.Where(n => n.CreatedAt < createdBeforeUtc).ExecuteDeleteAsync();
        }

        // Xóa nhật ký hoạt động cũ hơn mốc thời gian.
        public Task<int> DeleteActivityLogsBeforeAsync(DateTime createdBeforeUtc)
        {
            return _dbContext.ActivityLogs.Where(l => l.CreatedAt < createdBeforeUtc).ExecuteDeleteAsync();
        }

        // Xóa refresh token đã hết hạn từ trước mốc thời gian.
        public Task<int> DeleteRefreshTokensExpiredBeforeAsync(DateTime expiredBeforeUtc)
        {
            return _dbContext.RefreshTokens.Where(t => t.ExpiresAt < expiredBeforeUtc).ExecuteDeleteAsync();
        }
    }
}
