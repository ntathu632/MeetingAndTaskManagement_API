using MeetingAndTaskManagement_API.Services.Meetings;

namespace MeetingAndTaskManagement_API.BackgroundServices
{
    // Mỗi 30 giây: hủy các lượt giữ phòng quá hạn chờ hoàn tất cuộc họp để nhả phòng (BR-MTG-22)
    public class RoomHoldWorker : ScheduledWorker
    {
        public RoomHoldWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<RoomHoldWorker> logger)
            : base(scopeFactory, timeProvider, logger)
        {
        }

        protected override string Name => nameof(RoomHoldWorker);

        protected override TimeSpan DelayUntilNextRun(DateTime nowUtc) => TimeSpan.FromSeconds(30);

        protected override Task RunOnceAsync(IServiceProvider services, DateTime nowUtc) =>
            services.GetRequiredService<IMeetingService>().ReleaseExpiredHoldsAsync();
    }
}
