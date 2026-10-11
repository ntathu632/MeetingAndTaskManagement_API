namespace MeetingAndTaskManagement_API.BackgroundServices
{
    // Khung chung của tác vụ nền (SRS 2.2): chạy trong tiến trình API bằng BackgroundService, không dùng Hangfire.
    // Mỗi lượt chạy có phạm vi (scope) riêng; lỗi một lượt chỉ được ghi log, không làm dừng tác vụ
    public abstract class ScheduledWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger _logger;

        protected ScheduledWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger logger)
        {
            _scopeFactory = scopeFactory;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        protected abstract string Name { get; }

        // Thời gian chờ đến lượt chạy kế tiếp
        protected abstract TimeSpan DelayUntilNextRun(DateTime nowUtc);

        protected abstract Task RunOnceAsync(IServiceProvider services, DateTime nowUtc);

        // false: chờ tới lịch rồi mới chạy lần đầu (tác vụ hằng ngày không chạy ngay khi khởi động)
        protected virtual bool RunAtStartup => true;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                if (!RunAtStartup)
                {
                    await Task.Delay(DelayUntilNextRun(_timeProvider.GetUtcNow().UtcDateTime), stoppingToken);
                }

                while (!stoppingToken.IsCancellationRequested)
                {
                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        await RunOnceAsync(scope.ServiceProvider, _timeProvider.GetUtcNow().UtcDateTime);
                    }
                    catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                    {
                        _logger.LogError(exception, "Tác vụ nền {Worker} gặp lỗi, sẽ thử lại ở lượt sau", Name);
                    }

                    await Task.Delay(DelayUntilNextRun(_timeProvider.GetUtcNow().UtcDateTime), stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                // Ứng dụng đang tắt
            }
        }
    }
}
