using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public class SQLNotificationRepository : INotificationRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLNotificationRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> userIds)
        {
            return _dbContext.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync();
        }

        // Cài đặt một loại thông báo của nhiều người, để biết ai tắt loại này.
        public Task<List<NotificationSetting>> GetSettingsAsync(IReadOnlyCollection<int> userIds, string type)
        {
            return _dbContext.NotificationSettings.AsNoTracking()
                .Where(s => s.Type == type && userIds.Contains(s.UserId))
                .ToListAsync();
        }

        public Task<List<NotificationSetting>> GetUserSettingsAsync(int userId)
        {
            return _dbContext.NotificationSettings.Where(s => s.UserId == userId).ToListAsync();
        }

        public Task<AppUser?> GetUserAsync(int userId)
        {
            return _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId);
        }

        // Thông báo của một người, mới nhất trước, có thể chỉ lấy chưa đọc; có phân trang.
        public async Task<(List<Notification> Items, int TotalItems)> SearchAsync(int userId, bool unreadOnly, int page, int pageSize)
        {
            var query = _dbContext.Notifications.AsNoTracking().Where(n => n.UserId == userId);
            if (unreadOnly)
            {
                query = query.Where(n => !n.IsRead);
            }

            var totalItems = await query.CountAsync();
            var items = await query
                .OrderByDescending(n => n.CreatedAt)
                .ThenByDescending(n => n.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalItems);
        }

        public Task<int> CountUnreadAsync(int userId)
        {
            return _dbContext.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);
        }

        // Tìm thông báo kèm điều kiện đúng người nhận, nên không ai đọc hay sửa được thông báo của người khác bằng cách đoán id.
        public Task<Notification?> FindAsync(int id, int userId)
        {
            return _dbContext.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
        }

        // Đánh dấu đã đọc hàng loạt bằng một câu UPDATE (ExecuteUpdate), không nạp từng thông báo lên bộ nhớ.
        public Task<int> MarkAllReadAsync(int userId, DateTime readAt)
        {
            return _dbContext.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(n => n.IsRead, true)
                    .SetProperty(n => n.ReadAt, readAt));
        }

        public void Add(Notification notification)
        {
            _dbContext.Notifications.Add(notification);
        }

        public void Add(NotificationSetting setting)
        {
            _dbContext.NotificationSettings.Add(setting);
        }

        public void Add(EmailOutbox email)
        {
            _dbContext.EmailOutbox.Add(email);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
