using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Meetings
{
    public class SQLMeetingTaskRepository : IMeetingTaskRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLMeetingTaskRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Việc gắn với cuộc họp, theo thứ tự thời điểm liên kết, kèm công việc và người được giao.
        public Task<List<MeetingTask>> ListAsync(int meetingId)
        {
            return _dbContext.MeetingTasks.AsNoTracking()
                .Include(l => l.Task).ThenInclude(t => t.Assignee)
                .Where(l => l.MeetingId == meetingId)
                .OrderBy(l => l.LinkedAt).ThenBy(l => l.TaskId)
                .ToListAsync();
        }

        // Tìm liên kết giữa một cuộc họp và một công việc (có theo dõi thay đổi để xóa được).
        public Task<MeetingTask?> FindLinkAsync(int meetingId, int taskId)
        {
            return _dbContext.MeetingTasks.FirstOrDefaultAsync(l => l.MeetingId == meetingId && l.TaskId == taskId);
        }

        public Task<AppUser?> GetUserAsync(int userId)
        {
            return _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        }

        public Task<Project?> GetProjectAsync(int projectId)
        {
            return _dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId);
        }

        // Người này có thuộc dự án không (người được giao việc của dự án phải là thành viên).
        public Task<bool> IsProjectMemberAsync(int projectId, int userId)
        {
            return _dbContext.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId);
        }

        // Thêm công việc mới tạo từ cuộc họp.
        public void AddTask(WorkTask task)
        {
            _dbContext.Tasks.Add(task);
        }

        // Thêm liên kết cuộc họp với công việc.
        public void AddLink(MeetingTask link)
        {
            _dbContext.MeetingTasks.Add(link);
        }

        // Gỡ liên kết. Công việc vẫn còn.
        public void RemoveLink(MeetingTask link)
        {
            _dbContext.MeetingTasks.Remove(link);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
