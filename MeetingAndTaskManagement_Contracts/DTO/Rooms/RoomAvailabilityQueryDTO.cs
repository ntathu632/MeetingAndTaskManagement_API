namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    // GET /rooms/available (FR-ROOM-04). Giờ UTC (hậu tố Z). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class RoomAvailabilityQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public DateTimeOffset? Start { get; set; }
        public DateTimeOffset? End { get; set; }
        // Số người tham dự; bỏ trống = không lọc theo sức chứa
        public int? Capacity { get; set; }
        // Phòng phải có đủ mọi thiết bị trong danh sách
        public List<int> EquipmentIds { get; set; } = new();
        // Chỉ phòng ở địa điểm này (khớp đúng giá trị Location của phòng); bỏ trống = mọi địa điểm
        public string? Location { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
    }
}
