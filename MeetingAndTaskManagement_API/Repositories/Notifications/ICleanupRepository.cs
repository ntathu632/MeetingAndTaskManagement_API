namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public interface ICleanupRepository
    {
        // Mỗi hàm trả số dòng đã xóa
        Task<int> DeleteNotificationsBeforeAsync(DateTime createdBeforeUtc);
        Task<int> DeleteActivityLogsBeforeAsync(DateTime createdBeforeUtc);
        Task<int> DeleteRefreshTokensExpiredBeforeAsync(DateTime expiredBeforeUtc);
    }
}
