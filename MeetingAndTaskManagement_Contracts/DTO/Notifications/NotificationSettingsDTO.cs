namespace MeetingAndTaskManagement_Contracts.DTO.Notifications
{
    // GET /notifications/settings (FR-NTF-06): luôn đủ mọi loại trong SRS 6.15, loại chưa chỉnh lấy giá trị mặc định
    public class NotificationSettingsDTO
    {
        public int MeetingReminderMinutes { get; set; }
        public List<NotificationSettingItemDTO> Items { get; set; } = new();
    }
}
