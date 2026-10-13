using MeetingAndTaskManagement_API.Models.Domain;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public interface INotificationRepository
    {
        // Người nhận cần để áp BR-NTF-01 (đang hoạt động) và lấy email
        Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> userIds);
        // Cài đặt của một loại thông báo cho nhiều người.
        Task<List<NotificationSetting>> GetSettingsAsync(IReadOnlyCollection<int> userIds, string type);
        // Toàn bộ cài đặt thông báo của một người (có theo dõi thay đổi để sửa).
        Task<List<NotificationSetting>> GetUserSettingsAsync(int userId);
        // Người dùng theo id (có theo dõi thay đổi, để đổi số phút nhắc họp).
        Task<AppUser?> GetUserAsync(int userId);

        // Mới nhất trước
        Task<(List<Notification> Items, int TotalItems)> SearchAsync(int userId, bool unreadOnly, int page, int pageSize);
        // Số thông báo chưa đọc.
        Task<int> CountUnreadAsync(int userId);
        // Chỉ trả thông báo của đúng người dùng
        Task<Notification?> FindAsync(int id, int userId);
        // Trả số dòng đã đổi
        Task<int> MarkAllReadAsync(int userId, DateTime readAt);

        // Thêm thông báo mới.
        void Add(Notification notification);
        // Thêm cài đặt thông báo.
        void Add(NotificationSetting setting);
        // Thêm email vào hàng đợi cùng giao dịch với thông báo.
        void Add(EmailOutbox email);
        Task SaveChangesAsync();
    }
}
