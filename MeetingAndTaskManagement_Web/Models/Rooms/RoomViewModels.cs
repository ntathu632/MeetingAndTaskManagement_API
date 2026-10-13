using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;

namespace MeetingAndTaskManagement_Web.Models.Rooms
{
    public class RoomFilterViewModel
    {
        public string? Keyword { get; set; }
        public int? MinCapacity { get; set; }
        public int Page { get; set; } = 1;
    }

    public class RoomListViewModel
    {
        public RoomFilterViewModel Filter { get; set; } = new();
        public List<RoomDTO> Rooms { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
    }

    // Một ngày trong lịch sử dụng phòng
    public class RoomScheduleDay
    {
        public DateOnly Date { get; set; }
        public bool IsToday { get; set; }
        public List<RoomScheduleItemDTO> Items { get; set; } = new();
    }

    public class RoomScheduleViewModel
    {
        public RoomDTO Room { get; set; } = null!;
        public DateOnly WeekStart { get; set; }
        public DateOnly WeekEnd { get; set; }
        public List<RoomScheduleDay> Days { get; set; } = new();
    }

    // FR-ROOM-04: giờ nhập theo giờ Việt Nam
    public class RoomAvailabilityFormViewModel
    {
        public string? Keyword { get; set; }
        public int? RoomId { get; set; }
        [Display(Name = "Bắt đầu")]
        public DateTime? Start { get; set; }

        [Display(Name = "Kết thúc")]
        public DateTime? End { get; set; }

        [Display(Name = "Số người tham dự")]
        public int? Capacity { get; set; }

        public List<int> EquipmentIds { get; set; } = new();
        // Chỉ phòng ở địa điểm này (chọn từ trang chủ); trống = mọi địa điểm
        public string? Location { get; set; }
        public int Page { get; set; } = 1;
    }

    public class RoomAvailabilityViewModel
    {
        public RoomBookingFormViewModel? Booking { get; set; }
        public List<RoomScheduleItemDTO> SelectedRoomSchedule { get; set; } = new();
        // Các khung đã đặt trong hôm nay của từng phòng (lấy từ dashboard), để thẻ phòng hiện "Hôm nay đã đặt..."
        public Dictionary<int, List<MeetingAndTaskManagement_Contracts.DTO.Dashboard.DashboardSlotDTO>> RoomDayBookings { get; set; } = new();
        public RoomDTO? SelectedRoom { get; set; }
        public RoomAvailabilityFormViewModel Form { get; set; } = new();
        public List<EquipmentDTO> Equipment { get; set; } = new();
        public List<string> Locations { get; set; } = new();
        public HashSet<int> BusyRoomIds { get; set; } = new();
        // null khi chưa tìm
        public List<RoomDTO>? Results { get; set; }
        public PaginationViewModel? Pagination { get; set; }
    }
}
