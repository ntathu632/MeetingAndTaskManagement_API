using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Notifications
{
    public class SQLReminderRepository : IReminderRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLReminderRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Từng người tham dự (chưa từ chối, còn hoạt động) của các cuộc họp sắp bắt đầu, kèm số phút nhắc họ chọn. Service tự xét đã đến lúc nhắc chưa.
        public Task<List<MeetingReminderCandidate>> GetMeetingCandidatesAsync(DateTime nowUtc, DateTime upToUtc)
        {
            return _dbContext.MeetingParticipants.AsNoTracking()
                .Where(p => !p.Meeting.IsRoomBooking && p.Meeting.Status == MeetingStatus.Scheduled
                    && p.Meeting.StartTime > nowUtc && p.Meeting.StartTime <= upToUtc
                    && p.Response != ParticipantResponse.Declined
                    && p.User.IsActive && !p.User.IsAnonymized)
                .Select(p => new MeetingReminderCandidate(
                    p.MeetingId,
                    p.Meeting.Title,
                    p.Meeting.StartTime,
                    p.Meeting.Room == null ? null : p.Meeting.Room.Name,
                    p.UserId,
                    p.User.MeetingReminderMinutes))
                .ToListAsync();
        }

        // Công việc có hạn chót đúng ngày này mà chưa xong, để nhắc người được giao.
        public Task<List<TaskReminderCandidate>> GetTasksDueOnAsync(DateOnly dueDate)
        {
            return _dbContext.Tasks.AsNoTracking()
                .Where(t => t.DueDate == dueDate && t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled)
                .Select(t => new TaskReminderCandidate(t.Id, t.Title, dueDate, t.AssigneeId, t.AssignerId))
                .ToListAsync();
        }

        // Ghi lại một lần nhắc để không nhắc lặp. Bảng ReminderLogs có chỉ mục duy nhất theo (người, loại, đối tượng, thời điểm),
        // nên nếu đã có thì SaveChanges ném lỗi; bắt lỗi đó, bỏ bản ghi thừa và trả false nghĩa là "đã nhắc rồi".
        public async Task<bool> TryLogAsync(int userId, string reminderType, int entityId, DateTime scheduledFor, DateTime sentAtUtc)
        {
            var log = new ReminderLog { UserId = userId, ReminderType = reminderType, EntityId = entityId, ScheduledFor = scheduledFor, SentAt = sentAtUtc };
            _dbContext.ReminderLogs.Add(log);
            try
            {
                await _dbContext.SaveChangesAsync();
                return true;
            }
            catch (DbUpdateException)
            {
                // Vi phạm chỉ mục duy nhất: nhắc này đã được ghi từ trước
                _dbContext.Entry(log).State = EntityState.Detached;
                return false;
            }
        }
    }
}
