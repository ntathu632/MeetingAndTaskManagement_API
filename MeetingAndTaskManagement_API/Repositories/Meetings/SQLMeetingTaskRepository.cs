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

        public Task<List<MeetingTask>> ListAsync(int meetingId)
        {
            return _dbContext.MeetingTasks.AsNoTracking()
                .Include(l => l.Task).ThenInclude(t => t.Assignee)
                .Where(l => l.MeetingId == meetingId)
                .OrderBy(l => l.LinkedAt).ThenBy(l => l.TaskId)
                .ToListAsync();
        }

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

        public Task<bool> IsProjectMemberAsync(int projectId, int userId)
        {
            return _dbContext.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId);
        }

        public void AddTask(WorkTask task)
        {
            _dbContext.Tasks.Add(task);
        }

        public void AddLink(MeetingTask link)
        {
            _dbContext.MeetingTasks.Add(link);
        }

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
