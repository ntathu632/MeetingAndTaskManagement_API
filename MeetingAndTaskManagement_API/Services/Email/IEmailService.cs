namespace MeetingAndTaskManagement_API.Services.Email
{
    public interface IEmailService
    {
        // Trả false khi chưa cấu hình SMTP hoặc gửi lỗi; không ném lỗi để việc gửi email không làm hỏng nghiệp vụ chính
        Task<bool> TrySendAsync(string toEmail, string subject, string htmlBody);
    }
}
