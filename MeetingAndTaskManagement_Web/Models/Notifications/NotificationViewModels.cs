using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Notifications;

namespace MeetingAndTaskManagement_Web.Models.Notifications
{
    public class NotificationListViewModel
    {
        public bool UnreadOnly { get; set; }
        public List<NotificationDTO> Notifications { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
    }

    public class NotificationSettingsViewModel
    {
        public static readonly int[] ReminderOptions = { 5, 10, 15, 30, 60 };

        [Display(Name = "Nhắc trước giờ họp")]
        public int MeetingReminderMinutes { get; set; }

        public List<NotificationSettingItemViewModel> Items { get; set; } = new();
    }

    public class NotificationSettingItemViewModel
    {
        public string Type { get; set; } = string.Empty;
        public bool InApp { get; set; }
        public bool Email { get; set; }
    }
}
