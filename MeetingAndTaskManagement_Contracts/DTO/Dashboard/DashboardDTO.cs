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
        // Tình trạng đặt phòng hôm nay của mọi phòng đang hoạt động (cho biểu đồ tình trạng phòng họp)
        public List<DashboardRoomTimelineDTO> RoomTimelines { get; set; } = new();
        // Lựa chọn cho ô "Đặt phòng nhanh": thiết bị đang dùng và các địa điểm của phòng đang hoạt động
        public List<DashboardOptionDTO> EquipmentOptions { get; set; } = new();
        public List<string> Locations { get; set; } = new();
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
        // Phòng đang họp thì còn bao nhiêu phút nữa trống (làm tròn lên); null nếu phòng đang trống
        public int? MinutesUntilFree { get; set; }
        // Các khung giờ phòng được đặt trong hôm nay (cho biểu đồ tình trạng phòng)
        public List<DashboardSlotDTO> Bookings { get; set; } = new();
        public List<string> Equipment { get; set; } = new();
    }
}

namespace MeetingAndTaskManagement_Contracts.DTO.Dashboard
{
    public class DashboardOptionDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class DashboardSlotDTO
    {
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
    }
}

namespace MeetingAndTaskManagement_Contracts.DTO.Dashboard
{
    public class DashboardRoomTimelineDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<DashboardSlotDTO> Bookings { get; set; } = new();
    }
}
