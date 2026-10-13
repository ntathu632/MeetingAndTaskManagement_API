using MeetingAndTaskManagement_API.Services.Meetings;

namespace MeetingAndTaskManagement_API.BackgroundServices
{
    // Mỗi 30 giây: tự hủy cuộc họp quá 15 phút sau giờ bắt đầu mà chưa ai mở, lý do "Người chủ trì vắng mặt" (BR-MTG-23); tự kết thúc cuộc họp đang họp đã qua giờ kết thúc
    public class MeetingNoShowWorker : ScheduledWorker
    {
        public MeetingNoShowWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<MeetingNoShowWorker> logger)
            : base(scopeFactory, timeProvider, logger)
        {
        }

        protected override string Name => nameof(MeetingNoShowWorker);

        protected override TimeSpan DelayUntilNextRun(DateTime nowUtc) => TimeSpan.FromSeconds(30);

        protected override async Task RunOnceAsync(IServiceProvider services, DateTime nowUtc)
        {
            var meetingService = services.GetRequiredService<IMeetingService>();
            await meetingService.CancelNoShowMeetingsAsync();
            await meetingService.CloseOverdueMeetingsAsync();
        }
    }
}
