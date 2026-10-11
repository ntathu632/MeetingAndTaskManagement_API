using MeetingAndTaskManagement_API.Services.Notifications;

namespace MeetingAndTaskManagement_API.BackgroundServices
{
    // Mỗi phút: nhắc họp, nhắc hạn chót, báo quá hạn (FR-NTF-05, BR-NTF-02, BR-NTF-03)
    public class ReminderWorker : ScheduledWorker
    {
        public ReminderWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<ReminderWorker> logger)
            : base(scopeFactory, timeProvider, logger)
        {
        }

        protected override string Name => nameof(ReminderWorker);

        protected override TimeSpan DelayUntilNextRun(DateTime nowUtc) => TimeSpan.FromMinutes(1);

        protected override Task RunOnceAsync(IServiceProvider services, DateTime nowUtc) =>
            services.GetRequiredService<IReminderService>().RunAsync(nowUtc);
    }
}
