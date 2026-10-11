using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;

namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public interface INotificationService
    {
        // Các Service gọi sau khi thao tác đã lưu thành công (FR-NTF-01). Áp BR-NTF-01: bỏ qua người thực hiện (actorId)
        // và người bị vô hiệu; kênh trong ứng dụng và email theo NotificationSettings của từng người nhận.
        // Lỗi khi tạo thông báo chỉ được ghi log, không làm hỏng thao tác chính.
        Task NotifyAsync(string type, IEnumerable<int> recipientIds, int? actorId, string title, string message,
            string? entityType = null, int? entityId = null, string? link = null);

        Task<PagedResultDTO<NotificationDTO>> GetListAsync(int userId, NotificationQueryDTO query);
        Task<UnreadCountDTO> GetUnreadCountAsync(int userId);
        // FR-NTF-03: thông báo của người khác hoặc không có → NOT_FOUND; đã đọc rồi thì giữ nguyên ReadAt
        Task MarkReadAsync(int userId, int id);
        Task MarkAllReadAsync(int userId);

        Task<NotificationSettingsDTO> GetSettingsAsync(int userId);
        Task<NotificationSettingsDTO> UpdateSettingsAsync(int userId, UpdateNotificationSettingsRequestDTO request);
    }
}
