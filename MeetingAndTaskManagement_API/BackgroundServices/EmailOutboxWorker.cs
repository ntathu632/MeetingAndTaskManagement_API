using MeetingAndTaskManagement_API.Services.Notifications;

namespace MeetingAndTaskManagement_API.BackgroundServices
{
    // Mỗi phút: gửi email đang chờ trong EmailOutbox, thử lại theo BR-NTF-04 (FR-NTF-04)
    public class EmailOutboxWorker : ScheduledWorker
    {
        public EmailOutboxWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<EmailOutboxWorker> logger)
            : base(scopeFactory, timeProvider, logger)
        {
        }

        protected override string Name => nameof(EmailOutboxWorker);

        protected override TimeSpan DelayUntilNextRun(DateTime nowUtc) => TimeSpan.FromMinutes(1);

        protected override Task RunOnceAsync(IServiceProvider services, DateTime nowUtc) =>
            services.GetRequiredService<IEmailOutboxProcessor>().ProcessAsync(nowUtc);
    }
}
