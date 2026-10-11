namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Bảng TaskWatchers (SRS 7.3 bảng 18): người theo dõi công việc, khóa chính (TaskId, UserId)
    public class TaskWatcher
    {
        public int TaskId { get; set; }
        public int UserId { get; set; }
        public DateTime AddedAt { get; set; }

        public WorkTask Task { get; set; } = null!;
        public AppUser User { get; set; } = null!;
    }
}
