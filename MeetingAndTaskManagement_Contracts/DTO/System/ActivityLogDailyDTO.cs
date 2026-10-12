namespace MeetingAndTaskManagement_Contracts.DTO.System
{
    // Một ngày của GET /admin/activity-logs/daily: số thao tác trong ngày (giờ Việt Nam), dùng cho biểu đồ ở Tổng quan
    public class ActivityLogDailyDTO
    {
        public DateOnly Date { get; set; }
        public int Total { get; set; }
        public int Logins { get; set; }
        public int LoginsFailed { get; set; }
    }
}
