using MeetingAndTaskManagement_Contracts.DTO.System;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // Trang chủ khu quản trị
    public class AdminHomeViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int Rooms { get; set; }
        public int Equipment { get; set; }
        public int Labels { get; set; }
        public List<ActivityLogDTO> RecentLogs { get; set; } = new();
    }
}
