using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public interface INotificationRepository
    {
        // Người nhận cần để áp BR-NTF-01 (đang hoạt động) và lấy email
        Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> userIds);
        Task<List<NotificationSetting>> GetSettingsAsync(IReadOnlyCollection<int> userIds, string type);
        Task<List<NotificationSetting>> GetUserSettingsAsync(int userId);
        Task<AppUser?> GetUserAsync(int userId);

        // Mới nhất trước
        Task<(List<Notification> Items, int TotalItems)> SearchAsync(int userId, bool unreadOnly, int page, int pageSize);
        Task<int> CountUnreadAsync(int userId);
        // Chỉ trả thông báo của đúng người dùng
        Task<Notification?> FindAsync(int id, int userId);
        // Trả số dòng đã đổi
        Task<int> MarkAllReadAsync(int userId, DateTime readAt);

        void Add(Notification notification);
        void Add(NotificationSetting setting);
        void Add(EmailOutbox email);
        Task SaveChangesAsync();
    }
}
