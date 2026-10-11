namespace MeetingAndTaskManagement_API.Options
{
    // Username và AppPassword là bí mật: để trong User Secrets / biến môi trường, không để trong appsettings.json
    public class SmtpOptions
    {
        public const string SectionName = "Smtp";

        public string Host { get; set; } = "smtp.gmail.com";
        public int Port { get; set; } = 587;
        public string Username { get; set; } = string.Empty;
        public string AppPassword { get; set; } = string.Empty;
        public string FromName { get; set; } = "MeetSpace";

        // Máy chưa có secrets thì hệ thống vẫn chạy, chỉ bỏ qua việc gửi email
        public bool IsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(AppPassword);
    }
}
