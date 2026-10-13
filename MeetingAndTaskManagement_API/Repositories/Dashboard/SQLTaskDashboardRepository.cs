using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Dashboard
{
    public class SQLTaskDashboardRepository : ITaskDashboardRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLTaskDashboardRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Việc sắp đến hạn của tôi, hạn gần nhất trước, giới hạn số dòng hiển thị nhưng vẫn trả tổng số.
        public async Task<(List<WorkTask> Items, int TotalItems)> GetOpenTasksDueAsync(int userId, DateOnly dueFrom, DateOnly dueTo, int maxItems)
        {
            var query = OpenTasks(userId).Where(t => t.DueDate >= dueFrom && t.DueDate <= dueTo);
            return (await Take(query.OrderBy(t => t.DueDate), maxItems), await query.CountAsync());
        }

        // Việc quá hạn của tôi, quá hạn lâu nhất trước.
        public async Task<(List<WorkTask> Items, int TotalItems)> GetOverdueTasksAsync(int userId, DateOnly today, int maxItems)
        {
            var query = OpenTasks(userId).Where(t => t.DueDate < today);
            return (await Take(query.OrderBy(t => t.DueDate), maxItems), await query.CountAsync());
        }

        // Đếm việc được giao cho tôi theo trạng thái (không tính đã hủy).
        public async Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int userId)
        {
            return await _dbContext.Tasks.AsNoTracking()
                .Where(t => t.AssigneeId == userId && t.Status != WorkTaskStatus.Cancelled)
                .GroupBy(t => t.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);
        }

        // Công việc chưa xong có hạn chót; công việc không có hạn chót không bao giờ quá hạn (BR-TSK-04, BR-TSK-05)
        private IQueryable<WorkTask> OpenTasks(int userId)
        {
            return _dbContext.Tasks.AsNoTracking()
                .Where(t => t.AssigneeId == userId
                    && t.DueDate != null
                    && t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled);
        }

        // Lấy tối đa maxItems dòng đầu, kèm dự án. ThenBy Id để thứ tự ổn định khi trùng hạn chót.
        private static Task<List<WorkTask>> Take(IOrderedQueryable<WorkTask> query, int maxItems)
        {
            return query.ThenBy(t => t.Id).Take(maxItems).Include(t => t.Project).ToListAsync();
        }
    }
}
