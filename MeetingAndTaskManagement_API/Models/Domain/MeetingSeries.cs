namespace MeetingAndTaskManagement_API.Models.Domain
{
    // BR-MTG-12: chuỗi cuộc họp lặp lại; mỗi buổi là một dòng riêng ở bảng Meetings
    public class MeetingSeries
    {
        public int Id { get; set; }
        // RRULE theo RFC 5545, có UNTIL hoặc COUNT
        public string RecurrenceRule { get; set; } = string.Empty;
        // Giờ bắt đầu buổi đầu tiên (DTSTART, UTC)
        public DateTime SeriesStart { get; set; }
        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }

        public ICollection<Meeting> Meetings { get; set; } = new List<Meeting>();
    }
}
