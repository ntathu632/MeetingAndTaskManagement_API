using System.Net;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_Contracts.DTO;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;

namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public class NotificationService : INotificationService
    {
        // FR-NTF-06
        private static readonly int[] AllowedReminderMinutes = { 5, 10, 15, 30, 60 };

        private readonly INotificationRepository _notificationRepository;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(
            INotificationRepository notificationRepository,
            TimeProvider timeProvider,
            ILogger<NotificationService> logger)
        {
            _notificationRepository = notificationRepository;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public async Task NotifyAsync(string type, IEnumerable<int> recipientIds, int? actorId, string title, string message,
            string? entityType = null, int? entityId = null, string? link = null)
        {
            if (!NotificationTypes.All.Contains(type))
            {
                throw new ArgumentException($"Loại thông báo không hợp lệ: {type}", nameof(type));
            }

            try
            {
                var ids = recipientIds.Where(id => id != actorId).Distinct().ToList();
                if (ids.Count == 0)
                {
                    return;
                }

                var users = (await _notificationRepository.GetUsersAsync(ids))
                    .Where(u => u.IsActive && !u.IsAnonymized)
                    .ToList();
                var settings = (await _notificationRepository.GetSettingsAsync(users.Select(u => u.Id).ToList(), type))
                    .ToDictionary(s => s.UserId);
                var now = _timeProvider.GetUtcNow().UtcDateTime;
                var shortTitle = Truncate(title, 200);
                var shortMessage = Truncate(message, 500);

                foreach (var user in users)
                {
                    settings.TryGetValue(user.Id, out var setting);
                    var inApp = setting?.InApp ?? true;
                    var email = type == NotificationTypes.MeetingInvited || (setting?.Email ?? NotificationTypes.IsEmailOnByDefault(type));

                    if (inApp)
                    {
                        _notificationRepository.Add(new Notification
                        {
                            UserId = user.Id,
                            Type = type,
                            Title = shortTitle,
                            Message = shortMessage,
                            EntityType = entityType,
                            EntityId = entityId,
                            Link = link,
                            CreatedAt = now
                        });
                    }
                    if (email && !string.IsNullOrWhiteSpace(user.Email))
                    {
                        _notificationRepository.Add(new EmailOutbox
                        {
                            ToEmail = user.Email,
                            Subject = shortTitle,
                            HtmlBody = $"<p>{WebUtility.HtmlEncode(shortMessage)}</p>",
                            Status = EmailOutboxStatus.Pending,
                            NextAttemptAt = now,
                            CreatedAt = now
                        });
                    }
                }

                await _notificationRepository.SaveChangesAsync();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Không tạo được thông báo {Type}", type);
            }
        }

        public async Task<PagedResultDTO<NotificationDTO>> GetListAsync(int userId, NotificationQueryDTO query)
        {
            var page = query.Page < 1 ? 1 : query.Page;
            var pageSize = query.PageSize < 1 ? NotificationQueryDTO.DefaultPageSize : Math.Min(query.PageSize, NotificationQueryDTO.MaxPageSize);

            var (items, totalItems) = await _notificationRepository.SearchAsync(userId, query.UnreadOnly, page, pageSize);
            return new PagedResultDTO<NotificationDTO>
            {
                Items = items.Select(ToDTO).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize)
            };
        }

        public async Task<UnreadCountDTO> GetUnreadCountAsync(int userId)
        {
            return new UnreadCountDTO { Count = await _notificationRepository.CountUnreadAsync(userId) };
        }

        public async Task MarkReadAsync(int userId, int id)
        {
            var notification = await _notificationRepository.FindAsync(id, userId)
                ?? throw new AppException(ErrorCodes.NotFound, "Không tìm thấy thông báo");
            if (notification.IsRead)
            {
                return;
            }

            notification.IsRead = true;
            notification.ReadAt = _timeProvider.GetUtcNow().UtcDateTime;
            await _notificationRepository.SaveChangesAsync();
        }

        public Task MarkAllReadAsync(int userId)
        {
            return _notificationRepository.MarkAllReadAsync(userId, _timeProvider.GetUtcNow().UtcDateTime);
        }

        public async Task<NotificationSettingsDTO> GetSettingsAsync(int userId)
        {
            var user = await _notificationRepository.GetUserAsync(userId)
                ?? throw new AppException(ErrorCodes.NotFound, "Không tìm thấy người dùng");
            var settings = await _notificationRepository.GetUserSettingsAsync(userId);
            return ToDTO(user, settings);
        }

        public async Task<NotificationSettingsDTO> UpdateSettingsAsync(int userId, UpdateNotificationSettingsRequestDTO request)
        {
            if (request.MeetingReminderMinutes != null && !AllowedReminderMinutes.Contains(request.MeetingReminderMinutes.Value))
            {
                throw new AppException(ErrorCodes.ValidationError, "Thời gian nhắc họp phải là 5, 10, 15, 30 hoặc 60 phút");
            }
            if (request.Items != null && request.Items.Any(i => !NotificationTypes.All.Contains(i.Type)))
            {
                throw new AppException(ErrorCodes.ValidationError, "Có loại thông báo không hợp lệ");
            }

            var user = await _notificationRepository.GetUserAsync(userId)
                ?? throw new AppException(ErrorCodes.NotFound, "Không tìm thấy người dùng");
            var settings = await _notificationRepository.GetUserSettingsAsync(userId);

            if (request.MeetingReminderMinutes != null)
            {
                user.MeetingReminderMinutes = request.MeetingReminderMinutes.Value;
            }
            foreach (var item in request.Items ?? new List<NotificationSettingItemDTO>())
            {
                var existing = settings.FirstOrDefault(s => s.Type == item.Type);
                if (existing == null)
                {
                    existing = new NotificationSetting { UserId = userId, Type = item.Type };
                    settings.Add(existing);
                    _notificationRepository.Add(existing);
                }
                existing.InApp = item.InApp;
                existing.Email = item.Type == NotificationTypes.MeetingInvited || item.Email;
            }

            await _notificationRepository.SaveChangesAsync();
            return ToDTO(user, settings);
        }

        private static NotificationSettingsDTO ToDTO(AppUser user, List<NotificationSetting> settings)
        {
            return new NotificationSettingsDTO
            {
                MeetingReminderMinutes = user.MeetingReminderMinutes,
                Items = NotificationTypes.All.Select(type =>
                {
                    var setting = settings.FirstOrDefault(s => s.Type == type);
                    return new NotificationSettingItemDTO
                    {
                        Type = type,
                        InApp = setting?.InApp ?? true,
                        Email = type == NotificationTypes.MeetingInvited || (setting?.Email ?? NotificationTypes.IsEmailOnByDefault(type))
                    };
                }).ToList()
            };
        }

        private static NotificationDTO ToDTO(Notification notification)
        {
            return new NotificationDTO
            {
                Id = notification.Id,
                Type = notification.Type,
                Title = notification.Title,
                Message = notification.Message,
                EntityType = notification.EntityType,
                EntityId = notification.EntityId,
                Link = notification.Link,
                IsRead = notification.IsRead,
                ReadAt = notification.ReadAt,
                CreatedAt = notification.CreatedAt
            };
        }

        private static string Truncate(string value, int maxLength)
        {
            return value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
        }
    }
}
