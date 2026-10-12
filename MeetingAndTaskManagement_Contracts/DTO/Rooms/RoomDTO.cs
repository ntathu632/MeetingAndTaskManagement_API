namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    public class RoomDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Location { get; set; }
        public int Capacity { get; set; }
        public bool IsActive { get; set; }
        // Tên tệp ảnh trong thư mục images/rooms của ứng dụng Web; null nếu phòng chưa có ảnh
        public string? ImageFile { get; set; }
        // Gồm cả thiết bị đã ngừng dùng nếu phòng đã được gán từ trước (BR-ROOM-03)
        public List<EquipmentDTO> Equipment { get; set; } = new();
    }
}
