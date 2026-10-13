using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Minutes
{
    public class SQLMinutesRepository : IMinutesRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLMinutesRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Biên bản của cuộc họp (có theo dõi thay đổi), null nếu chưa có.
        public Task<MeetingMinutes?> GetByMeetingIdAsync(int meetingId)
        {
            return _dbContext.MeetingMinutes.FirstOrDefaultAsync(m => m.MeetingId == meetingId);
        }

        public void Add(MeetingMinutes minutes)
        {
            _dbContext.MeetingMinutes.Add(minutes);
        }

        // Lưu biên bản. Hai trường hợp đều quy về ConcurrencyConflictException: RowVersion không khớp (người khác vừa sửa), hoặc chỉ mục duy nhất MeetingId bị vi phạm (hai người cùng tạo biên bản đầu tiên).
        public async Task SaveChangesAsync()
        {
            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrencyConflictException();
            }
            catch (DbUpdateException)
            {
                // Chỉ mục duy nhất MeetingId: hai người cùng lưu biên bản đầu tiên, người lưu sau thua
                throw new ConcurrencyConflictException();
            }
        }
    }
}
