namespace MeetingAndTaskManagement_API.Services.Notifications
{
    public interface IReminderService
    {
        // FR-NTF-05: tạo các nhắc nhở đã đến hạn (nhắc họp, nhắc hạn chót, báo quá hạn), mỗi nhắc đúng một lần; trả số thông báo đã tạo
        Task<int> RunAsync(DateTime nowUtc);
    }
}
