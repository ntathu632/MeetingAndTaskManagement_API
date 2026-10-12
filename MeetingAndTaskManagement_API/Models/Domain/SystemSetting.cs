namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng SystemSettings (SRS 7.3 bảng 30): cặp khóa – giá trị, khóa chuỗi. Không lưu bí mật (mật khẩu SMTP, khóa JWT)
    public class SystemSetting
    {
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
    }

    public static class SystemSettingKeys
    {
        public const string WorkdayStart = "WorkdayStart";
        public const string WorkdayEnd = "WorkdayEnd";
        public const string WorkingDays = "WorkingDays";
        public const string DefaultReminderMinutes = "DefaultReminderMinutes";
    }
}
