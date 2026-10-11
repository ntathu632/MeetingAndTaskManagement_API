namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    // Một người tham dự của cuộc họp sắp diễn ra, kèm thời gian nhắc họ đã chọn (FR-NTF-06)
    public record MeetingReminderCandidate(int MeetingId, string Title, DateTime StartTime, string? RoomName, int UserId, int ReminderMinutes);

    // Công việc có hạn chót, chưa Done / Cancelled
    public record TaskReminderCandidate(int TaskId, string Title, DateOnly DueDate, int AssigneeId, int AssignerId);

    public interface IReminderRepository
    {
        // BR-NTF-02: cuộc họp Scheduled bắt đầu trong (nowUtc, upToUtc], người tham dự có phản hồi ≠ Declined và còn hoạt động
        Task<List<MeetingReminderCandidate>> GetMeetingCandidatesAsync(DateTime nowUtc, DateTime upToUtc);

        // BR-NTF-03: công việc có hạn chót đúng ngày này (theo ngày Việt Nam), Status ∉ {Done, Cancelled}
        Task<List<TaskReminderCandidate>> GetTasksDueOnAsync(DateOnly dueDate);

        // Ghi ReminderLogs; trả false nếu (người, loại, đối tượng, thời điểm) đã có, nghĩa là nhắc này đã được gửi rồi (chỉ mục duy nhất)
        Task<bool> TryLogAsync(int userId, string reminderType, int entityId, DateTime scheduledFor, DateTime sentAtUtc);
    }
}
