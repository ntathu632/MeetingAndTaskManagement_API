namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public interface ICleanupService
    {
        // Dọn dữ liệu quá hạn lưu giữ; trả tổng số dòng đã xóa
        Task<int> RunAsync(DateTime nowUtc);
    }
}
