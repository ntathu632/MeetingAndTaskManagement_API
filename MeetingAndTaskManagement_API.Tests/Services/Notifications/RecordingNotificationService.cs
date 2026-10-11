using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;

namespace MeetingAndTaskManagement_API.Tests.Services.Notifications
{
    // Ghi nhớ các thông báo mà Service được kiểm thử đã yêu cầu tạo
    public class RecordingNotificationService : INotificationService
    {
        public record Entry(string Type, int[] RecipientIds, int? ActorId, string Title, string Message, string? EntityType, int? EntityId, string? Link);

        public List<Entry> Entries { get; } = new();

        public Task NotifyAsync(string type, IEnumerable<int> recipientIds, int? actorId, string title, string message,
            string? entityType = null, int? entityId = null, string? link = null)
        {
            Entries.Add(new Entry(type, recipientIds.ToArray(), actorId, title, message, entityType, entityId, link));
            return Task.CompletedTask;
        }

        public Task<PagedResultDTO<NotificationDTO>> GetListAsync(int userId, NotificationQueryDTO query) => throw new NotSupportedException();

        public Task<UnreadCountDTO> GetUnreadCountAsync(int userId) => throw new NotSupportedException();

        public Task MarkReadAsync(int userId, int id) => throw new NotSupportedException();

        public Task MarkAllReadAsync(int userId) => throw new NotSupportedException();

        public Task<NotificationSettingsDTO> GetSettingsAsync(int userId) => throw new NotSupportedException();

        public Task<NotificationSettingsDTO> UpdateSettingsAsync(int userId, UpdateNotificationSettingsRequestDTO request) => throw new NotSupportedException();
    }
}
