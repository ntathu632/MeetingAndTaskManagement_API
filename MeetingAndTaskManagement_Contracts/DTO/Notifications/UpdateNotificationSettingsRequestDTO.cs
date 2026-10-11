namespace MeetingAndTaskManagement_Contracts.DTO.Notifications
{
    // PUT /notifications/settings (FR-NTF-06): chỉ cập nhật những phần có gửi lên
    public class UpdateNotificationSettingsRequestDTO
    {
        // Thuộc {5, 10, 15, 30, 60}
        public int? MeetingReminderMinutes { get; set; }
        public List<NotificationSettingItemDTO>? Items { get; set; }
    }
}
