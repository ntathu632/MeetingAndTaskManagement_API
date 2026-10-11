namespace MeetingAndTaskManagement_Contracts.DTO.Calendar
{
    // GET /calendar (FR-CAL-01): khoảng thời gian UTC (hậu tố Z), tối đa 62 ngày
    public class CalendarQueryDTO
    {
        public const int MaxDays = 62;

        public DateTimeOffset? From { get; set; }
        public DateTimeOffset? To { get; set; }
    }
}
