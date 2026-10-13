using MeetingAndTaskManagement_Contracts.DTO.System;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // Trang chủ khu quản trị
    public class AdminHomeViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int InactiveUsers { get; set; }
        public int AdminCount { get; set; }
        public int ManagerCount { get; set; }
        public int MemberCount { get; set; }
        public int Departments { get; set; }
        public int Rooms { get; set; }
        public int AvailableRooms { get; set; }
        // Tỷ lệ giờ phòng được đặt hôm nay (số liệu của Dashboard phòng họp)
        public int UtilizationPercent { get; set; }
        public int Equipment { get; set; }
        public int Labels { get; set; }
        public SystemSettingsDTO Settings { get; set; } = new();
        public List<ActivityLogDTO> RecentLogs { get; set; } = new();
    }
}
