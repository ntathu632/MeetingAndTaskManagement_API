namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    // GET /rooms (FR-ROOM-03). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class RoomQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public string? Keyword { get; set; }
        public string? Location { get; set; }
        public bool? IsActive { get; set; }
        public int? MinCapacity { get; set; }
        // Phòng phải có đủ mọi thiết bị trong danh sách; truyền lặp lại: equipmentIds=1&equipmentIds=2
        public List<int> EquipmentIds { get; set; } = new();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
        // name | capacity
        public string SortBy { get; set; } = "name";
    }
}
