namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    // GET /rooms/{id}/schedule (FR-ROOM-03): ngày theo giờ Việt Nam (BR-GEN-01), gồm cả ngày From và ngày To, tối đa 31 ngày
    public class RoomScheduleQueryDTO
    {
        public const int MaxDays = 31;

        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
    }
}
