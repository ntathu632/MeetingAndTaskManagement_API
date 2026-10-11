namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Chống gửi trùng nhắc nhở (BR-NTF-02, BR-NTF-03)
    public class ReminderLog
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string ReminderType { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public DateTime ScheduledFor { get; set; }
        public DateTime SentAt { get; set; }

        public AppUser? User { get; set; }
    }
}
