using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Reports
{
    public class SQLReportRepository : IReportRepository
    {
        // Trạng thái được tính vào báo cáo cuộc họp.
        private static readonly MeetingStatus[] ScheduleStatuses = { MeetingStatus.Scheduled, MeetingStatus.InProgress, MeetingStatus.Closed };

        private readonly AppDbContext _dbContext;

        public SQLReportRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // BR-RPT-01: công việc chưa hủy, có hạn chót trong khoảng, hoặc không có hạn chót và được tạo trong khoảng
        public Task<List<TaskReportRow>> GetTasksAsync(TaskReportCriteria criteria)
        {
            var from = criteria.From;
            var to = criteria.To;
            var fromUtc = criteria.FromUtc;
            var toUtc = criteria.ToUtc;
            var query = _dbContext.Tasks.AsNoTracking()
                .Where(t => t.Status != WorkTaskStatus.Cancelled
                    && ((t.DueDate != null && t.DueDate >= from && t.DueDate <= to)
                        || (t.DueDate == null && t.CreatedAt >= fromUtc && t.CreatedAt < toUtc)));

            if (!criteria.IsAdmin)
            {
                var managedIds = criteria.ManagedDepartmentIds;
                var ledIds = criteria.LedProjectIds;
                query = query.Where(t => (t.Assignee.DepartmentId != null && managedIds.Contains(t.Assignee.DepartmentId.Value))
                    || (t.ProjectId != null && ledIds.Contains(t.ProjectId.Value)));
            }
            if (criteria.DepartmentId != null)
            {
                query = query.Where(t => t.Assignee.DepartmentId == criteria.DepartmentId);
            }
            if (criteria.ProjectId != null)
            {
                query = query.Where(t => t.ProjectId == criteria.ProjectId);
            }

            return query.Select(t => new TaskReportRow(
                    t.Status,
                    t.DueDate,
                    t.CompletedAt,
                    t.AssigneeId,
                    t.Assignee.FullName,
                    t.Assignee.DepartmentId,
                    t.Assignee.Department == null ? null : t.Assignee.Department.Name,
                    t.ProjectId,
                    t.Project == null ? null : t.Project.Name))
                .ToListAsync();
        }

        // Các dự án mà người này là trưởng dự án.
        public Task<List<int>> GetLedProjectIdsAsync(int userId)
        {
            return _dbContext.ProjectMembers.AsNoTracking()
                .Where(m => m.UserId == userId && m.ProjectRole == ProjectRole.Lead)
                .Select(m => m.ProjectId)
                .ToListAsync();
        }

        public Task<List<NamedItem>> GetDepartmentsAsync()
        {
            return _dbContext.Departments.AsNoTracking()
                .OrderBy(d => d.Name)
                .Select(d => new NamedItem(d.Id, d.Name))
                .ToListAsync();
        }

        public Task<List<NamedItem>> GetRoomsAsync()
        {
            return _dbContext.Rooms.AsNoTracking()
                .OrderBy(r => r.Name)
                .Select(r => new NamedItem(r.Id, r.Name))
                .ToListAsync();
        }

        // Cuộc họp bắt đầu trong khoảng, kèm điểm danh của những người đã được điểm danh (bỏ trạng thái chưa điểm danh).
        public Task<List<MeetingReportRow>> GetMeetingsAsync(DateTime fromUtc, DateTime toUtc)
        {
            return _dbContext.Meetings.AsNoTracking()
                .Where(m => ScheduleStatuses.Contains(m.Status) && m.StartTime >= fromUtc && m.StartTime < toUtc)
                .Select(m => new MeetingReportRow(
                    m.Status,
                    m.StartTime,
                    m.EndTime,
                    m.RoomId,
                    m.Organizer.DepartmentId,
                    m.Participants
                        .Where(p => p.Attendance != Attendance.Unknown)
                        .Select(p => new AttendanceRow(p.User.DepartmentId, p.Attendance))
                        .ToList(), m.IsRoomBooking))
                .ToListAsync();
        }
    }
}
