using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Hàng đợi email (BR-NTF-04): lỗi thì thử lại sau 5 phút, tối đa 3 lần
    public class EmailOutbox
    {
        public int Id { get; set; }
        public string ToEmail { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string HtmlBody { get; set; } = string.Empty;
        public EmailOutboxStatus Status { get; set; } = EmailOutboxStatus.Pending;
        public int Attempts { get; set; }
        public DateTime NextAttemptAt { get; set; }
        public string? LastError { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
