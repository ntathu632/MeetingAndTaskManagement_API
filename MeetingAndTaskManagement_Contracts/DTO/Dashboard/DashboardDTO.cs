namespace MeetingAndTaskManagement_Contracts.DTO.Dashboard
{
    // GET /dashboard: số liệu trang chủ của người đang đăng nhập
    public class DashboardDTO
    {
        // Phòng đang hoạt động
        public int TotalRooms { get; set; }
        // Phòng đang hoạt động và không có cuộc họp nào diễn ra ngay lúc này
        public int AvailableRooms { get; set; }
        // Cuộc họp hôm nay (giờ Việt Nam) mà người dùng tham dự
        public int MyMeetingsToday { get; set; }
        // Tỷ lệ giờ phòng được đặt hôm nay trên tổng giờ làm việc (08:00 đến 17:00) của các phòng, làm tròn phần trăm
        public int UtilizationPercent { get; set; }
        // Chênh lệch điểm phần trăm so với hôm qua (có thể âm)
        public int UtilizationDelta { get; set; }
        public List<DashboardMeetingDTO> TodaySchedule { get; set; } = new();
        public List<DashboardRoomDTO> FeaturedRooms { get; set; } = new();
    }

    public class DashboardMeetingDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public string? RoomName { get; set; }
        // Tên dự án nếu có, ngược lại là phòng ban của người tổ chức
        public string? Context { get; set; }
    }

    public class DashboardRoomDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Capacity { get; set; }
        // Tên tệp ảnh trong images/rooms của ứng dụng Web; null nếu chưa có ảnh
        public string? ImageFile { get; set; }
        public bool IsBusyNow { get; set; }
        public List<string> Equipment { get; set; } = new();
    }
}
