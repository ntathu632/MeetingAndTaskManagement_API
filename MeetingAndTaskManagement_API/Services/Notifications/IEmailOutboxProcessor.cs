namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public interface IEmailOutboxProcessor
    {
        // FR-NTF-04, BR-NTF-04: gửi các email đến hạn trong EmailOutbox; trả số email đã xử lý
        Task<int> ProcessAsync(DateTime nowUtc);
    }
}
