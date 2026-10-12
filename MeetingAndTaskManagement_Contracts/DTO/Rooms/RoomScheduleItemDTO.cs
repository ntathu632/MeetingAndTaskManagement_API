using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    // Một lượt sử dụng phòng. Cuộc họp Riêng tư mà người xem không tham dự chỉ có Start, End và Busy = true (BR-MTG-16)
    public class RoomScheduleItemDTO
    {
        public bool IsRoomBooking { get; set; }
        public int? MeetingId { get; set; }
        public string? Title { get; set; }
        public string? OrganizerName { get; set; }
        public MeetingStatus? Status { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public bool Busy { get; set; }
    }
}
