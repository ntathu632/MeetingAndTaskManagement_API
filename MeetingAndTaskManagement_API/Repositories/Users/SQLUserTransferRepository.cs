using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public class SQLUserTransferRepository : IUserTransferRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLUserTransferRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<AppUser?> GetUserAsync(int id)
        {
            return _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        }

        // Công việc chưa xong mà người này là người nhận hoặc người giao, để chuyển sang người khác.
        public Task<List<WorkTask>> GetOpenTasksAsync(int userId)
        {
            return _dbContext.Tasks
                .Include(t => t.Project).ThenInclude(p => p!.Members)
                .Where(t => (t.AssigneeId == userId || t.AssignerId == userId)
                    && t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled)
                .OrderBy(t => t.Id)
                .ToListAsync();
        }

        // Cuộc họp Nháp hoặc Đã lên lịch do người này tổ chức, để chuyển giao quyền tổ chức.
        public Task<List<Meeting>> GetOpenMeetingsAsync(int userId)
        {
            return _dbContext.Meetings
                .Include(m => m.Participants)
                .Where(m => m.OrganizerId == userId
                    && (m.Status == MeetingStatus.Draft || m.Status == MeetingStatus.Scheduled))
                .OrderBy(m => m.StartTime).ThenBy(m => m.Id)
                .ToListAsync();
        }

        // Cùng định nghĩa với UserRepository.GetProjectNamesWhereSoleActiveLeadAsync (BR-PRJ-03)
        public Task<List<Project>> GetSoleLeadProjectsAsync(int userId)
        {
            return _dbContext.Projects
                .Include(p => p.Members)
                .Where(p => !p.IsArchived
                    && p.Members.Any(m => m.UserId == userId && m.ProjectRole == ProjectRole.Lead)
                    && !p.Members.Any(m => m.UserId != userId && m.ProjectRole == ProjectRole.Lead && m.User.IsActive))
                .OrderBy(p => p.Name)
                .ToListAsync();
        }

        public void AddTaskHistory(TaskHistory history)
        {
            _dbContext.TaskHistories.Add(history);
        }

        // Lưu thay đổi. Nếu RowVersion không khớp (người khác vừa sửa bản ghi này) thì đổi sang ConcurrencyConflictException để Service trả 412.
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
        }
    }
}
