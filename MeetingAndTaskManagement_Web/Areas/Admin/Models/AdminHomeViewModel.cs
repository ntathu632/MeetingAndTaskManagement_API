using MeetingAndTaskManagement_Contracts.DTO.Reports;
using MeetingAndTaskManagement_Contracts.DTO.System;
using MeetingAndTaskManagement_Web.Models;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // Trang chủ khu quản trị
    public class AdminHomeViewModel
    {
        public int TotalUsers { get; set; }
        public int ActiveUsers { get; set; }
        public int InactiveUsers { get; set; }
        public int Departments { get; set; }
        public int Rooms { get; set; }
        public int AvailableRooms { get; set; }
        // Tỷ lệ giờ phòng được đặt hôm nay (số liệu của Dashboard phòng họp)
        public int UtilizationPercent { get; set; }
        public int ActiveEquipment { get; set; }
        public int InactiveEquipment { get; set; }

        // Biểu đồ phòng họp: khoảng 7, 30 hoặc 90 ngày gần nhất
        public int Days { get; set; }
        public List<RoomReportRowDTO> RoomUsage { get; set; } = new();

        // Hoạt động theo người dùng, phân trang
        public List<ActivityLogUserSummaryDTO> UserActivities { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
    }
}
