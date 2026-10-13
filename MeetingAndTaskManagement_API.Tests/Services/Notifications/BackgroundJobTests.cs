using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Notifications;
using MeetingAndTaskManagement_API.Services.Email;
using MeetingAndTaskManagement_API.Services.Notifications;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeetingAndTaskManagement_API.Tests.Services.Notifications
{
    public class BackgroundJobTests
    {
        // Thứ Hai 2026-10-12 08:00 giờ Việt Nam
        private static readonly DateTime Now = new(2026, 10, 12, 1, 0, 0, DateTimeKind.Utc);

        private static DateTime Vn(int day, int hour, int minute = 0) =>
            DateTime.SpecifyKind(new DateTime(2026, 10, day, hour, minute, 0).AddHours(-7), DateTimeKind.Utc);

        // ---------- EmailOutboxWorker (FR-NTF-04, BR-NTF-04) ----------

        private static EmailOutbox NewEmail(int id, string to = "nhung.le@congty.vn", EmailOutboxStatus status = EmailOutboxStatus.Pending, int attempts = 0, DateTime? due = null) => new()
        {
            Id = id,
            ToEmail = to,
            Subject = "Lời mời họp: Giao ban đầu tuần",
            HtmlBody = "<p>Nội dung</p>",
            Status = status,
            Attempts = attempts,
            NextAttemptAt = due ?? Now.AddMinutes(-1),
            CreatedAt = Now.AddMinutes(-10)
        };

        private static (EmailOutboxProcessor Processor, FakeEmailOutboxRepository Repository, FakeEmailService Email) NewProcessor(params EmailOutbox[] emails)
        {
            var repository = new FakeEmailOutboxRepository(emails);
            var email = new FakeEmailService();
            return (new EmailOutboxProcessor(repository, email, NullLogger<EmailOutboxProcessor>.Instance), repository, email);
        }

        [Fact]
        public async Task EmailOutbox_SendsDueEmails_AndMarksThemSent()
        {
            var (processor, repository, email) = NewProcessor(NewEmail(1), NewEmail(2, due: Now.AddMinutes(30)));

            var processed = await processor.ProcessAsync(Now);

            Assert.Equal(1, processed);
            Assert.Equal(new[] { "nhung.le@congty.vn" }, email.Sent.Select(s => s.To));
            Assert.Equal(EmailOutboxStatus.Sent, repository.Find(1).Status);
            Assert.Equal(1, repository.Find(1).Attempts);
            Assert.Equal(EmailOutboxStatus.Pending, repository.Find(2).Status);
        }

        [Fact]
        public async Task EmailOutbox_WhenSendingFails_RetriesAfterFiveMinutes_AndFailsAfterThreeAttempts()
        {
            var (processor, repository, email) = NewProcessor(NewEmail(1));
            email.Succeeds = false;

            await processor.ProcessAsync(Now);
            var afterFirst = repository.Find(1);
            Assert.Equal(EmailOutboxStatus.Pending, afterFirst.Status);
            Assert.Equal(1, afterFirst.Attempts);
            Assert.Equal(Now.AddMinutes(5), afterFirst.NextAttemptAt);

            // Chưa đến hạn thử lại thì không gửi lại
            await processor.ProcessAsync(Now.AddMinutes(1));
            Assert.Equal(1, repository.Find(1).Attempts);

            await processor.ProcessAsync(Now.AddMinutes(5));
            await processor.ProcessAsync(Now.AddMinutes(10));

            var final = repository.Find(1);
            Assert.Equal(EmailOutboxStatus.Failed, final.Status);
            Assert.Equal(3, final.Attempts);
            Assert.NotNull(final.LastError);
            Assert.Equal(3, email.Sent.Count);

            // Đã Failed thì không bao giờ được lấy lại
            await processor.ProcessAsync(Now.AddHours(1));
            Assert.Equal(3, email.Sent.Count);
        }

        [Fact]
        public async Task EmailOutbox_WithoutSmtpSecretsWaitsAndSendsWhenConfigured()
        {
            var (processor, repository, email) = NewProcessor(NewEmail(1));
            email.Configured = false;

            await processor.ProcessAsync(Now);

            Assert.Empty(email.Sent);
            Assert.Equal(EmailOutboxStatus.Pending, repository.Find(1).Status);
            Assert.Equal(0, repository.Find(1).Attempts);
            email.Configured = true;
            await processor.ProcessAsync(Now.Add(EmailOutboxProcessor.RetryDelay));
            Assert.Single(email.Sent);
            Assert.Equal(EmailOutboxStatus.Sent, repository.Find(1).Status);
        }

        [Theory]
        [InlineData("hung.dang@mtms.local")]
        [InlineData("nguoi.dung@mail.invalid")]
        [InlineData("a@Demo.LOCAL")]
        public async Task EmailOutbox_NeverSendsToUnroutableDemoAddresses(string address)
        {
            var (processor, repository, email) = NewProcessor(NewEmail(1, to: address));

            await processor.ProcessAsync(Now);

            Assert.Empty(email.Sent);
            Assert.Equal(EmailOutboxStatus.Failed, repository.Find(1).Status);
        }

        [Fact]
        public async Task EmailOutbox_TwoOverlappingRunsNeverSendTheSameEmailTwice()
        {
            var (processor, repository, email) = NewProcessor(NewEmail(1));

            // Lượt thứ nhất thuê email nhưng chưa kịp ghi kết quả (đang gửi): lượt thứ hai không được lấy lại
            var claimed = await repository.ClaimDueAsync(Now, TimeSpan.FromMinutes(5), 50);
            var second = await processor.ProcessAsync(Now.AddSeconds(30));

            Assert.Single(claimed);
            Assert.Equal(0, second);
            Assert.Empty(email.Sent);
        }

        // ---------- ReminderWorker (FR-NTF-05, BR-NTF-02, BR-NTF-03) ----------

        private static (ReminderService Service, FakeReminderRepository Repository, RecordingNotificationService Notifications) NewReminderService()
        {
            var repository = new FakeReminderRepository();
            var notifications = new RecordingNotificationService();
            return (new ReminderService(repository, notifications), repository, notifications);
        }

        [Fact]
        public async Task MeetingReminder_IsCreatedOnceForEachPerson_WhenTheirReminderTimeHasArrived()
        {
            var (service, repository, notifications) = NewReminderService();
            repository.MeetingCandidates.Add(new MeetingReminderCandidate(7, "Giao ban đầu tuần", Now.AddMinutes(10), "Phòng M1", UserId: 4, ReminderMinutes: 15));
            repository.MeetingCandidates.Add(new MeetingReminderCandidate(7, "Giao ban đầu tuần", Now.AddMinutes(10), "Phòng M1", UserId: 5, ReminderMinutes: 5));

            var first = await service.RunAsync(Now);
            var again = await service.RunAsync(Now.AddMinutes(1));

            Assert.Equal(1, first);
            Assert.Equal(0, again);
            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.MeetingReminder, entry.Type);
            Assert.Equal(new[] { 4 }, entry.RecipientIds);
            Assert.Null(entry.ActorId);
            Assert.Equal("/Meetings/Details/7", entry.Link);
            Assert.Contains("Phòng M1", entry.Message);
            Assert.Contains("08:10 12/10/2026", entry.Message);
        }

        [Fact]
        public async Task MeetingReminder_ForAPersonWithALaterReminderTime_ArrivesWhenTheirTimeComes()
        {
            var (service, repository, notifications) = NewReminderService();
            repository.MeetingCandidates.Add(new MeetingReminderCandidate(7, "Giao ban đầu tuần", Now.AddMinutes(10), null, UserId: 5, ReminderMinutes: 5));

            await service.RunAsync(Now);
            Assert.Empty(notifications.Entries);
            await service.RunAsync(Now.AddMinutes(5));

            Assert.Equal(new[] { 5 }, Assert.Single(notifications.Entries).RecipientIds);
        }

        [Fact]
        public async Task MeetingReminder_AMovedMeetingGetsANewReminder_BecauseTheScheduledTimeChanged()
        {
            var (service, repository, notifications) = NewReminderService();
            repository.MeetingCandidates.Add(new MeetingReminderCandidate(7, "Giao ban đầu tuần", Now.AddMinutes(10), null, UserId: 4, ReminderMinutes: 15));
            await service.RunAsync(Now);

            repository.MeetingCandidates.Clear();
            repository.MeetingCandidates.Add(new MeetingReminderCandidate(7, "Giao ban đầu tuần", Now.AddMinutes(40), null, UserId: 4, ReminderMinutes: 15));
            await service.RunAsync(Now.AddMinutes(25));

            Assert.Equal(2, notifications.Entries.Count);
        }

        [Fact]
        public async Task TaskDeadlines_AreRemindedFrom8amVietnamTime_NotBefore()
        {
            var (service, repository, notifications) = NewReminderService();
            repository.TasksByDueDate[new DateOnly(2026, 10, 13)] = new() { new TaskReminderCandidate(30, "Viết tài liệu hướng dẫn", new DateOnly(2026, 10, 13), 4, 9) };

            var beforeEight = await service.RunAsync(Vn(12, 7, 59));
            var atEight = await service.RunAsync(Vn(12, 8));

            Assert.Equal(0, beforeEight);
            Assert.Equal(1, atEight);
            var entry = Assert.Single(notifications.Entries);
            Assert.Equal(NotificationTypes.TaskDueSoon, entry.Type);
            Assert.Equal(new[] { 4 }, entry.RecipientIds);
            Assert.Equal("/Tasks/Details/30", entry.Link);
        }

        [Fact]
        public async Task OverdueTasks_NotifyBothAssigneeAndAssigner_EachExactlyOnce_AndOnlyOnceWhenTheyAreTheSamePerson()
        {
            var (service, repository, notifications) = NewReminderService();
            repository.TasksByDueDate[new DateOnly(2026, 10, 11)] = new()
            {
                new TaskReminderCandidate(31, "Cập nhật bảng giá quý IV", new DateOnly(2026, 10, 11), 4, 9),
                new TaskReminderCandidate(32, "Tự giao cho mình", new DateOnly(2026, 10, 11), 4, 4)
            };

            var created = await service.RunAsync(Vn(12, 9));
            var again = await service.RunAsync(Vn(12, 10));

            Assert.Equal(3, created);
            Assert.Equal(0, again);
            Assert.All(notifications.Entries, e => Assert.Equal(NotificationTypes.TaskOverdue, e.Type));
            Assert.Equal(new[] { 4, 4, 9 }, notifications.Entries.SelectMany(e => e.RecipientIds).OrderBy(id => id));
        }

        [Fact]
        public async Task TaskReminder_AfterTheDeadlineIsMoved_RemindsAgainForTheNewDeadline()
        {
            var (service, repository, notifications) = NewReminderService();
            repository.TasksByDueDate[new DateOnly(2026, 10, 13)] = new() { new TaskReminderCandidate(30, "Việc A", new DateOnly(2026, 10, 13), 4, 9) };
            await service.RunAsync(Vn(12, 8));

            repository.TasksByDueDate.Clear();
            repository.TasksByDueDate[new DateOnly(2026, 10, 14)] = new() { new TaskReminderCandidate(30, "Việc A", new DateOnly(2026, 10, 14), 4, 9) };
            await service.RunAsync(Vn(13, 8));

            Assert.Equal(2, notifications.Entries.Count);
        }

        // ---------- CleanupWorker ----------

        [Fact]
        public async Task Cleanup_UsesTheRetentionPeriods()
        {
            var repository = new FakeCleanupRepository();
            var service = new CleanupService(repository, NullLogger<CleanupService>.Instance);

            var deleted = await service.RunAsync(Now);

            Assert.Equal(Now.AddDays(-90), repository.NotificationsBefore);
            Assert.Equal(Now.AddDays(-180), repository.LogsBefore);
            Assert.Equal(Now.AddDays(-30), repository.TokensBefore);
            Assert.Equal(6, deleted);
        }

        private class FakeEmailService : IEmailService
        {
            public bool Configured { get; set; } = true;
            public bool Succeeds { get; set; } = true;
            public List<(string To, string Subject)> Sent { get; } = new();

            public bool IsConfigured => Configured;

            public Task<bool> TrySendAsync(string toEmail, string subject, string htmlBody)
            {
                Sent.Add((toEmail, subject));
                return Task.FromResult(Succeeds);
            }
        }

        private class FakeEmailOutboxRepository : IEmailOutboxRepository
        {
            private readonly List<EmailOutbox> _emails;

            public FakeEmailOutboxRepository(IEnumerable<EmailOutbox> emails)
            {
                _emails = emails.ToList();
            }

            public EmailOutbox Find(int id) => _emails.Single(e => e.Id == id);

            public Task<List<EmailOutbox>> ClaimDueAsync(DateTime nowUtc, TimeSpan lease, int batchSize)
            {
                var due = _emails.Where(e => e.Status == EmailOutboxStatus.Pending && e.NextAttemptAt <= nowUtc).OrderBy(e => e.Id).Take(batchSize).ToList();
                // Giống bản SQL: trả bản sao và đẩy hạn của bản gốc ra sau thời gian thuê
                var copies = due.Select(e => new EmailOutbox
                {
                    Id = e.Id, ToEmail = e.ToEmail, Subject = e.Subject, HtmlBody = e.HtmlBody, Status = e.Status, Attempts = e.Attempts, NextAttemptAt = e.NextAttemptAt
                }).ToList();
                foreach (var email in due)
                {
                    email.NextAttemptAt = nowUtc.Add(lease);
                }
                return Task.FromResult(copies);
            }

            public Task AddAsync(EmailOutbox email)
            {
                _emails.Add(email);
                return Task.CompletedTask;
            }

            public Task UpdateAfterAttemptAsync(int id, EmailOutboxStatus status, int attempts, DateTime nextAttemptAt, string? lastError)
            {
                var email = Find(id);
                email.Status = status;
                email.Attempts = attempts;
                email.NextAttemptAt = nextAttemptAt;
                email.LastError = lastError;
                return Task.CompletedTask;
            }
        }

        private class FakeReminderRepository : IReminderRepository
        {
            private readonly HashSet<(int, string, int, DateTime)> _logs = new();

            public List<MeetingReminderCandidate> MeetingCandidates { get; } = new();
            public Dictionary<DateOnly, List<TaskReminderCandidate>> TasksByDueDate { get; } = new();

            public Task<List<MeetingReminderCandidate>> GetMeetingCandidatesAsync(DateTime nowUtc, DateTime upToUtc) =>
                Task.FromResult(MeetingCandidates.Where(c => c.StartTime > nowUtc && c.StartTime <= upToUtc).ToList());

            public Task<List<TaskReminderCandidate>> GetTasksDueOnAsync(DateOnly dueDate) =>
                Task.FromResult(TasksByDueDate.TryGetValue(dueDate, out var tasks) ? tasks.ToList() : new List<TaskReminderCandidate>());

            public Task<bool> TryLogAsync(int userId, string reminderType, int entityId, DateTime scheduledFor, DateTime sentAtUtc) =>
                Task.FromResult(_logs.Add((userId, reminderType, entityId, scheduledFor)));
        }

        private class FakeCleanupRepository : ICleanupRepository
        {
            public DateTime NotificationsBefore { get; private set; }
            public DateTime LogsBefore { get; private set; }
            public DateTime TokensBefore { get; private set; }

            public Task<int> DeleteNotificationsBeforeAsync(DateTime createdBeforeUtc)
            {
                NotificationsBefore = createdBeforeUtc;
                return Task.FromResult(1);
            }

            public Task<int> DeleteActivityLogsBeforeAsync(DateTime createdBeforeUtc)
            {
                LogsBefore = createdBeforeUtc;
                return Task.FromResult(2);
            }

            public Task<int> DeleteRefreshTokensExpiredBeforeAsync(DateTime expiredBeforeUtc)
            {
                TokensBefore = expiredBeforeUtc;
                return Task.FromResult(3);
            }
        }
    }
}
