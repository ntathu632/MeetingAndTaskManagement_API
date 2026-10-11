namespace MeetingAndTaskManagement_Contracts.DTO.Notifications
{
    public class NotificationSettingItemDTO
    {
        public string Type { get; set; } = string.Empty;
        public bool InApp { get; set; }
        public bool Email { get; set; }
    }
}
