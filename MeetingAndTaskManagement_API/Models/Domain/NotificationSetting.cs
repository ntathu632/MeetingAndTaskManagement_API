namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Khóa chính (UserId, Type); chưa có dòng thì dùng mặc định ở SRS 6.15
    public class NotificationSetting
    {
        public int UserId { get; set; }
        public string Type { get; set; } = string.Empty;
        public bool InApp { get; set; }
        public bool Email { get; set; }

        public AppUser? User { get; set; }
    }
}
