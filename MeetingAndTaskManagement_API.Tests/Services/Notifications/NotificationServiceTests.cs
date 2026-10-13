using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;
using MeetingAndTaskManagement_Contracts.Enums;
using MeetingAndTaskManagement_Contracts.Errors;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeetingAndTaskManagement_API.Tests.Services.Notifications
{
    public class NotificationServiceTests
    {
        private static NotificationService NewService(FakeNotificationRepository repository) =>
            new(repository, TimeProvider.System, NullLogger<NotificationService>.Instance);

        private static AppUser NewUser(int id, bool active = true) => new()
        {
            Id = id,
            FullName = $"Người dùng {id}",
            Email = $"user{id}@mtms.local",
            IsActive = active
        };

        private static async Task AssertErrorAsync(string code, Func<Task> action)
        {
            var exception = await Assert.ThrowsAsync<AppException>(action);
            Assert.Equal(code, exception.Code);
        }

        [Fact]
        public async Task InvitationEmailCannotBeDisabledInSettings()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);
            var result = await service.UpdateSettingsAsync(2, new UpdateNotificationSettingsRequestDTO
            {
                Items = new() { new() { Type = NotificationTypes.MeetingInvited, InApp = true, Email = false } }
            });
            Assert.True(result.Items.Single(item => item.Type == NotificationTypes.MeetingInvited).Email);
            await service.NotifyAsync(NotificationTypes.MeetingInvited, new[] { 2 }, 1, "Invitation", "Meeting invitation");
            Assert.Single(repository.Emails);
        }

        [Fact]
        public async Task Notify_SkipsActorAndInactiveUsers()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.AddRange(new[] { NewUser(1), NewUser(2), NewUser(3, active: false) });
            var service = NewService(repository);

            await service.NotifyAsync(NotificationTypes.MeetingUpdated, new[] { 1, 2, 3 }, actorId: 1, "Cuộc họp được sửa", "Nội dung");

            var notification = Assert.Single(repository.Notifications);
            Assert.Equal(2, notification.UserId);
        }

        [Fact]
        public async Task Notify_WithoutSetting_UsesDefaultChannels()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);

            await service.NotifyAsync(NotificationTypes.MeetingInvited, new[] { 2 }, 1, "Lời mời", "Bạn được mời");
            await service.NotifyAsync(NotificationTypes.MeetingDeclined, new[] { 2 }, 1, "Từ chối", "Có người từ chối");

            Assert.Equal(2, repository.Notifications.Count);
            var email = Assert.Single(repository.Emails);
            Assert.Equal("Lời mời", email.Subject);
            Assert.Equal(EmailOutboxStatus.Pending, email.Status);
        }

        [Fact]
        public async Task Notify_FollowsRecipientSettings()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.AddRange(new[] { NewUser(2), NewUser(3) });
            repository.Settings.Add(new NotificationSetting { UserId = 2, Type = NotificationTypes.MeetingInvited, InApp = false, Email = false });
            repository.Settings.Add(new NotificationSetting { UserId = 3, Type = NotificationTypes.MeetingDeclined, InApp = true, Email = true });
            var service = NewService(repository);

            await service.NotifyAsync(NotificationTypes.MeetingInvited, new[] { 2 }, 1, "Lời mời", "Bạn được mời");
            await service.NotifyAsync(NotificationTypes.MeetingDeclined, new[] { 3 }, 1, "Từ chối", "Có người từ chối");

            var notification = Assert.Single(repository.Notifications);
            Assert.Equal(3, notification.UserId);
            Assert.Equal(2, repository.Emails.Count);
            Assert.Contains(repository.Emails, email => email.ToEmail == "user2@mtms.local");
            Assert.Contains(repository.Emails, email => email.ToEmail == "user3@mtms.local");
        }

        [Fact]
        public async Task Notify_EncodesEmailBodyAndTruncatesLongText()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);

            await service.NotifyAsync(NotificationTypes.TaskAssigned, new[] { 2 }, 1, new string('a', 300), "<b>x</b>" + new string('b', 600));

            var notification = Assert.Single(repository.Notifications);
            Assert.Equal(200, notification.Title.Length);
            Assert.Equal(500, notification.Message.Length);
            var email = Assert.Single(repository.Emails);
            Assert.DoesNotContain("<b>", email.HtmlBody);
        }

        [Fact]
        public async Task Notify_UnknownType_Throws()
        {
            var service = NewService(new FakeNotificationRepository());

            await Assert.ThrowsAsync<ArgumentException>(() => service.NotifyAsync("UNKNOWN", new[] { 2 }, 1, "t", "m"));
        }

        [Fact]
        public async Task Notify_WhenSavingFails_DoesNotThrow()
        {
            var repository = new FakeNotificationRepository { FailOnSave = true };
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);

            await service.NotifyAsync(NotificationTypes.MeetingInvited, new[] { 2 }, 1, "t", "m");

            Assert.Empty(repository.Notifications);
        }

        [Fact]
        public async Task MarkRead_SetsReadAtOnce()
        {
            var repository = new FakeNotificationRepository();
            repository.Notifications.Add(new Notification { Id = 5, UserId = 2 });
            var service = NewService(repository);

            await service.MarkReadAsync(2, 5);
            var readAt = repository.Notifications[0].ReadAt;
            await service.MarkReadAsync(2, 5);

            Assert.True(repository.Notifications[0].IsRead);
            Assert.NotNull(readAt);
            Assert.Equal(readAt, repository.Notifications[0].ReadAt);
        }

        [Fact]
        public async Task MarkRead_OfAnotherUser_ReturnsNotFound()
        {
            var repository = new FakeNotificationRepository();
            repository.Notifications.Add(new Notification { Id = 5, UserId = 2 });
            var service = NewService(repository);

            await AssertErrorAsync(ErrorCodes.NotFound, () => service.MarkReadAsync(3, 5));
            Assert.False(repository.Notifications[0].IsRead);
        }

        [Fact]
        public async Task MarkAllRead_OnlyAffectsCurrentUser()
        {
            var repository = new FakeNotificationRepository();
            repository.Notifications.AddRange(new[]
            {
                new Notification { Id = 1, UserId = 2 },
                new Notification { Id = 2, UserId = 2 },
                new Notification { Id = 3, UserId = 3 }
            });
            var service = NewService(repository);

            await service.MarkAllReadAsync(2);

            Assert.Equal(0, (await service.GetUnreadCountAsync(2)).Count);
            Assert.Equal(1, (await service.GetUnreadCountAsync(3)).Count);
        }

        [Fact]
        public async Task GetList_FiltersUnreadAndPages()
        {
            var repository = new FakeNotificationRepository();
            for (var i = 1; i <= 5; i++)
            {
                repository.Notifications.Add(new Notification { Id = i, UserId = 2, IsRead = i % 2 == 0, CreatedAt = DateTime.UtcNow.AddMinutes(i) });
            }
            var service = NewService(repository);

            var result = await service.GetListAsync(2, new NotificationQueryDTO { UnreadOnly = true, Page = 1, PageSize = 2 });

            Assert.Equal(3, result.TotalItems);
            Assert.Equal(2, result.TotalPages);
            Assert.Equal(new[] { 5, 3 }, result.Items.Select(n => n.Id));
        }

        [Fact]
        public async Task GetSettings_ReturnsEveryTypeWithDefaults()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            repository.Settings.Add(new NotificationSetting { UserId = 2, Type = NotificationTypes.TaskUpdated, InApp = false, Email = true });
            var service = NewService(repository);

            var result = await service.GetSettingsAsync(2);

            Assert.Equal(NotificationTypes.All.Count, result.Items.Count);
            Assert.Equal(15, result.MeetingReminderMinutes);
            Assert.True(result.Items.Single(i => i.Type == NotificationTypes.MeetingInvited).Email);
            Assert.False(result.Items.Single(i => i.Type == NotificationTypes.MeetingReminder).Email);
            var changed = result.Items.Single(i => i.Type == NotificationTypes.TaskUpdated);
            Assert.False(changed.InApp);
            Assert.True(changed.Email);
        }

        [Fact]
        public async Task UpdateSettings_SavesItemsAndReminderMinutes()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);

            var result = await service.UpdateSettingsAsync(2, new UpdateNotificationSettingsRequestDTO
            {
                MeetingReminderMinutes = 30,
                Items = new List<NotificationSettingItemDTO>
                {
                    new() { Type = NotificationTypes.MeetingReminder, InApp = true, Email = true }
                }
            });

            Assert.Equal(30, result.MeetingReminderMinutes);
            Assert.True(result.Items.Single(i => i.Type == NotificationTypes.MeetingReminder).Email);
            Assert.Equal(30, repository.Users[0].MeetingReminderMinutes);
            Assert.Single(repository.Settings);
        }

        [Fact]
        public async Task UpdateSettings_UpdatesExistingRowInsteadOfAddingDuplicate()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            repository.Settings.Add(new NotificationSetting { UserId = 2, Type = NotificationTypes.TaskOverdue, InApp = true, Email = true });
            var service = NewService(repository);

            await service.UpdateSettingsAsync(2, new UpdateNotificationSettingsRequestDTO
            {
                Items = new List<NotificationSettingItemDTO> { new() { Type = NotificationTypes.TaskOverdue, InApp = false, Email = false } }
            });

            var setting = Assert.Single(repository.Settings);
            Assert.False(setting.InApp);
            Assert.False(setting.Email);
        }

        [Theory]
        [InlineData(7)]
        [InlineData(0)]
        [InlineData(120)]
        public async Task UpdateSettings_InvalidReminderMinutes_ReturnsValidationError(int minutes)
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);

            await AssertErrorAsync(ErrorCodes.ValidationError,
                () => service.UpdateSettingsAsync(2, new UpdateNotificationSettingsRequestDTO { MeetingReminderMinutes = minutes }));
        }

        [Fact]
        public async Task UpdateSettings_UnknownType_ReturnsValidationError()
        {
            var repository = new FakeNotificationRepository();
            repository.Users.Add(NewUser(2));
            var service = NewService(repository);

            await AssertErrorAsync(ErrorCodes.ValidationError, () => service.UpdateSettingsAsync(2, new UpdateNotificationSettingsRequestDTO
            {
                Items = new List<NotificationSettingItemDTO> { new() { Type = "UNKNOWN", InApp = true, Email = true } }
            }));
        }

        private class FakeNotificationRepository : INotificationRepository
        {
            private readonly List<Notification> _pendingNotifications = new();
            private readonly List<NotificationSetting> _pendingSettings = new();
            private readonly List<EmailOutbox> _pendingEmails = new();

            public List<AppUser> Users { get; } = new();
            public List<Notification> Notifications { get; } = new();
            public List<NotificationSetting> Settings { get; } = new();
            public List<EmailOutbox> Emails { get; } = new();
            public bool FailOnSave { get; set; }

            public Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> userIds) =>
                Task.FromResult(Users.Where(u => userIds.Contains(u.Id)).ToList());

            public Task<List<NotificationSetting>> GetSettingsAsync(IReadOnlyCollection<int> userIds, string type) =>
                Task.FromResult(Settings.Where(s => s.Type == type && userIds.Contains(s.UserId)).ToList());

            public Task<List<NotificationSetting>> GetUserSettingsAsync(int userId) =>
                Task.FromResult(Settings.Where(s => s.UserId == userId).ToList());

            public Task<AppUser?> GetUserAsync(int userId) =>
                Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));

            public Task<(List<Notification> Items, int TotalItems)> SearchAsync(int userId, bool unreadOnly, int page, int pageSize)
            {
                var query = Notifications.Where(n => n.UserId == userId && (!unreadOnly || !n.IsRead)).ToList();
                var items = query.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                    .Skip((page - 1) * pageSize).Take(pageSize).ToList();
                return Task.FromResult((items, query.Count));
            }

            public Task<int> CountUnreadAsync(int userId) =>
                Task.FromResult(Notifications.Count(n => n.UserId == userId && !n.IsRead));

            public Task<Notification?> FindAsync(int id, int userId) =>
                Task.FromResult(Notifications.FirstOrDefault(n => n.Id == id && n.UserId == userId));

            public Task<int> MarkAllReadAsync(int userId, DateTime readAt)
            {
                var unread = Notifications.Where(n => n.UserId == userId && !n.IsRead).ToList();
                foreach (var notification in unread)
                {
                    notification.IsRead = true;
                    notification.ReadAt = readAt;
                }
                return Task.FromResult(unread.Count);
            }

            public void Add(Notification notification) => _pendingNotifications.Add(notification);

            public void Add(NotificationSetting setting) => _pendingSettings.Add(setting);

            public void Add(EmailOutbox email) => _pendingEmails.Add(email);

            public Task SaveChangesAsync()
            {
                if (FailOnSave)
                {
                    throw new InvalidOperationException("Lỗi giả lập khi lưu");
                }

                Notifications.AddRange(_pendingNotifications);
                Settings.AddRange(_pendingSettings.Except(Settings));
                Emails.AddRange(_pendingEmails);
                _pendingNotifications.Clear();
                _pendingSettings.Clear();
                _pendingEmails.Clear();
                return Task.CompletedTask;
            }
        }
    }
}
