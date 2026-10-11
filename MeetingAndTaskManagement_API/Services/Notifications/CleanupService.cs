using MeetingAndTaskManagement_API.Repositories.Notifications;

namespace MeetingAndTaskManagement_API.Services.Notifications
{
    // SRS 2.2: xóa thông báo cũ hơn 90 ngày, nhật ký hoạt động cũ hơn 180 ngày, refresh token hết hạn hơn 30 ngày
    public class CleanupService : ICleanupService
    {
        public const int NotificationRetentionDays = 90;
        public const int ActivityLogRetentionDays = 180;
        public const int RefreshTokenRetentionDays = 30;

        private readonly ICleanupRepository _repository;
        private readonly ILogger<CleanupService> _logger;

        public CleanupService(ICleanupRepository repository, ILogger<CleanupService> logger)
        {
            _repository = repository;
            _logger = logger;
        }

        public async Task<int> RunAsync(DateTime nowUtc)
        {
            var notifications = await _repository.DeleteNotificationsBeforeAsync(nowUtc.AddDays(-NotificationRetentionDays));
            var logs = await _repository.DeleteActivityLogsBeforeAsync(nowUtc.AddDays(-ActivityLogRetentionDays));
            var tokens = await _repository.DeleteRefreshTokensExpiredBeforeAsync(nowUtc.AddDays(-RefreshTokenRetentionDays));

            _logger.LogInformation("Dọn dữ liệu: {Notifications} thông báo, {Logs} nhật ký, {Tokens} refresh token", notifications, logs, tokens);
            return notifications + logs + tokens;
        }
    }
}
