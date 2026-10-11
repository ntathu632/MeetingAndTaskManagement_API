namespace MeetingAndTaskManagement_API.Services.Email
{
    // Xếp email vào EmailOutbox để gửi nền, không làm chậm request gốc (FR-NTF-04, BR-NTF-04)
    public interface IEmailQueue
    {
        Task EnqueueAsync(string toEmail, string subject, string htmlBody);
    }
}
