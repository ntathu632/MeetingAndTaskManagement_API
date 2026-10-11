using MeetingAndTaskManagement_API.Services.Notifications;

namespace MeetingAndTaskManagement_API.BackgroundServices
{
    // Mỗi ngày lúc 02:00 giờ Việt Nam: dọn thông báo, nhật ký hoạt động và refresh token quá hạn lưu giữ (SRS 2.2)
    public class CleanupWorker : ScheduledWorker
    {
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
        private static readonly TimeSpan RunAt = TimeSpan.FromHours(2);

        public CleanupWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<CleanupWorker> logger)
            : base(scopeFactory, timeProvider, logger)
        {
        }

        protected override string Name => nameof(CleanupWorker);

        // Chờ đến 02:00 rồi mới chạy lần đầu, không dọn ngay khi khởi động
        protected override bool RunAtStartup => false;

        protected override TimeSpan DelayUntilNextRun(DateTime nowUtc)
        {
            var nowVietnam = nowUtc + VietnamOffset;
            var next = nowVietnam.Date + RunAt;
            if (next <= nowVietnam)
            {
                next = next.AddDays(1);
            }
            return next - nowVietnam;
        }

        protected override Task RunOnceAsync(IServiceProvider services, DateTime nowUtc) =>
            services.GetRequiredService<ICleanupService>().RunAsync(nowUtc);
    }
}
