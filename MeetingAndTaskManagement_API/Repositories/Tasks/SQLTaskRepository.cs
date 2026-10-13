using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Tasks
{
    public class SQLTaskRepository : ITaskRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLTaskRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Danh sách công việc: bắt đầu từ tập công việc người dùng được xem (VisibleTasks), thu hẹp theo phạm vi, rồi cộng dần các bộ lọc.
        // Đếm tổng trước khi cắt trang để phân trang hiển thị đúng số trang.
        public async Task<(List<WorkTask> Items, int TotalItems)> SearchAsync(TaskSearchCriteria criteria)
        {
            var query = VisibleTasks(criteria.UserId, criteria.IsAdmin, criteria.ManagedDepartmentIds);

            query = criteria.Scope switch
            {
                TaskListScope.Mine => query.Where(t => t.AssigneeId == criteria.UserId),
                TaskListScope.Assigned => query.Where(t => t.AssignerId == criteria.UserId),
                TaskListScope.Project => query.Where(t => t.ProjectId == criteria.ProjectId),
                TaskListScope.Meeting => query.Where(t => t.MeetingId == criteria.MeetingId),
                TaskListScope.Watching => query.Where(t => t.Watchers.Any(w => w.UserId == criteria.UserId)),
                _ => query
            };

            if (criteria.Status != null)
            {
                query = query.Where(t => t.Status == criteria.Status);
            }
            // Tab "Cần làm" và "Đã xong": chưa xong là mọi trạng thái trừ Hoàn thành và Hủy.
            if (criteria.Completed != null)
            {
                query = criteria.Completed.Value
                    ? query.Where(t => t.Status == WorkTaskStatus.Done)
                    : query.Where(t => t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled);
            }
            if (criteria.Priority != null)
            {
                query = query.Where(t => t.Priority == criteria.Priority);
            }
            if (criteria.DueFrom != null)
            {
                query = query.Where(t => t.DueDate >= criteria.DueFrom);
            }
            if (criteria.DueTo != null)
            {
                query = query.Where(t => t.DueDate <= criteria.DueTo);
            }
            // Quá hạn: có hạn chót đã qua, và chưa Hoàn thành hay Hủy. Việc không có hạn chót thì không bao giờ quá hạn.
            if (criteria.Overdue == true)
            {
                var today = criteria.Today;
                query = query.Where(t => t.DueDate != null && t.Status != WorkTaskStatus.Done && t.Status != WorkTaskStatus.Cancelled && t.DueDate < today);
            }
            if (criteria.NoDueDate == true)
            {
                query = query.Where(t => t.DueDate == null);
            }
            if (!string.IsNullOrWhiteSpace(criteria.Keyword))
            {
                var keyword = criteria.Keyword.Trim();
                query = query.Where(t => t.Title.Contains(keyword));
            }

            var totalItems = await query.CountAsync();

            // Sắp theo độ ưu tiên thì phải quy ra số (Khẩn cấp = 3 ... Thấp = 0) vì cột lưu enum không sắp được theo mức độ.
            // Sắp theo hạn chót thì việc không có hạn chót đẩy xuống cuối (OrderBy theo "hạn null" trước).
            var ordered = criteria.SortBy switch
            {
                TaskSortField.Priority => criteria.Descending
                    ? query.OrderByDescending(t => t.Priority == TaskPriority.Urgent ? 3 : t.Priority == TaskPriority.High ? 2 : t.Priority == TaskPriority.Medium ? 1 : 0)
                    : query.OrderBy(t => t.Priority == TaskPriority.Urgent ? 3 : t.Priority == TaskPriority.High ? 2 : t.Priority == TaskPriority.Medium ? 1 : 0),
                TaskSortField.CreatedAt => criteria.Descending ? query.OrderByDescending(t => t.CreatedAt) : query.OrderBy(t => t.CreatedAt),
                TaskSortField.Title => criteria.Descending ? query.OrderByDescending(t => t.Title) : query.OrderBy(t => t.Title),
                // Công việc không có hạn chót xếp cuối
                _ => criteria.Descending
                    ? query.OrderBy(t => t.DueDate == null).ThenByDescending(t => t.DueDate)
                    : query.OrderBy(t => t.DueDate == null).ThenBy(t => t.DueDate)
            };

            var items = await ordered
                .ThenBy(t => t.Id)
                .Skip((criteria.Page - 1) * criteria.PageSize)
                .Take(criteria.PageSize)
                .Include(t => t.Assignee)
                .Include(t => t.Project)
                .ToListAsync();

            return (items, totalItems);
        }

        // Một cột của bảng Kanban: công việc theo trạng thái, của dự án đang xem hoặc của riêng người dùng, xếp theo SortOrder.
        public async Task<(List<WorkTask> Items, int TotalItems)> GetBoardColumnAsync(TaskBoardCriteria criteria)
        {
            var query = VisibleTasks(criteria.UserId, criteria.IsAdmin, criteria.ManagedDepartmentIds)
                .Where(t => t.Status == criteria.Status);
            query = criteria.ProjectId != null
                ? query.Where(t => t.ProjectId == criteria.ProjectId)
                : query.Where(t => t.AssigneeId == criteria.UserId);

            var totalItems = await query.CountAsync();
            var items = await query
                .OrderBy(t => t.SortOrder)
                .ThenBy(t => t.Id)
                .Take(criteria.MaxCards)
                .Include(t => t.Assignee)
                .Include(t => t.Project).ThenInclude(p => p!.Members)
                .ToListAsync();

            return (items, totalItems);
        }

        // SortOrder nhỏ nhất của cột. Dùng khi kéo một thẻ lên đầu cột: đặt giá trị nhỏ hơn số này.
        public Task<double?> GetFirstSortOrderAsync(WorkTaskStatus status, int excludedTaskId)
        {
            return _dbContext.Tasks
                .Where(t => t.Status == status && t.Id != excludedTaskId)
                .MinAsync(t => (double?)t.SortOrder);
        }

        // SortOrder liền sau một giá trị trong cột. Kéo thẻ vào giữa hai thẻ thì lấy trung bình hai SortOrder, nên SortOrder là số thực (double).
        public Task<double?> GetNextSortOrderAsync(WorkTaskStatus status, double sortOrder, int excludedTaskId)
        {
            return _dbContext.Tasks
                .Where(t => t.Status == status && t.Id != excludedTaskId && t.SortOrder > sortOrder)
                .MinAsync(t => (double?)t.SortOrder);
        }

        // BR-TSK-06: người giao, người được giao, thành viên dự án, người tham dự cuộc họp nguồn, người quản lý phòng ban của người được giao
        private IQueryable<WorkTask> VisibleTasks(int userId, bool isAdmin, IReadOnlyCollection<int> managedIds)
        {
            var query = _dbContext.Tasks.AsNoTracking().AsQueryable();
            if (isAdmin)
            {
                return query;
            }

            return query.Where(t => t.AssigneeId == userId
                || t.AssignerId == userId
                || (t.ProjectId != null && t.Project!.Members.Any(m => m.UserId == userId))
                || t.Watchers.Any(w => w.UserId == userId)
                || (t.MeetingId != null && _dbContext.MeetingParticipants.Any(p => p.MeetingId == t.MeetingId && p.UserId == userId))
                || (t.Assignee.DepartmentId != null && managedIds.Contains(t.Assignee.DepartmentId.Value)));
        }

        // Chi tiết công việc kèm dự án, người giao, người nhận, người theo dõi, nhãn (không theo dõi thay đổi).
        public Task<WorkTask?> GetByIdAsync(int id)
        {
            return _dbContext.Tasks.AsNoTracking()
                .Include(t => t.Project).ThenInclude(p => p!.Members)
                .Include(t => t.Assigner)
                .Include(t => t.Assignee)
                .Include(t => t.Watchers).ThenInclude(w => w.User)
                .Include(t => t.Labels).ThenInclude(l => l.Label)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        // Như GetByIdAsync nhưng có theo dõi thay đổi, dùng khi sửa.
        public Task<WorkTask?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Tasks
                .Include(t => t.Project).ThenInclude(p => p!.Members)
                .Include(t => t.Assigner)
                .Include(t => t.Assignee)
                .Include(t => t.Watchers).ThenInclude(w => w.User)
                .Include(t => t.Labels).ThenInclude(l => l.Label)
                .AsSplitQuery()
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        public async Task<(List<TaskComment> Items, int TotalItems)> GetCommentsAsync(int taskId, int page, int pageSize)
        {
            var query = _dbContext.TaskComments.AsNoTracking().Where(c => c.TaskId == taskId);
            var totalItems = await query.CountAsync();
            var items = await query
                .OrderBy(c => c.CreatedAt)
                .ThenBy(c => c.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(c => c.User)
                .Include(c => c.Mentions).ThenInclude(m => m.User)
                .AsSplitQuery()
                .ToListAsync();

            return (items, totalItems);
        }

        public Task<TaskComment?> GetCommentAsync(int taskId, int commentId)
        {
            return _dbContext.TaskComments
                .Include(c => c.User)
                .Include(c => c.Mentions).ThenInclude(m => m.User)
                .AsSplitQuery()
                .FirstOrDefaultAsync(c => c.Id == commentId && c.TaskId == taskId);
        }

        public void AddComment(TaskComment comment)
        {
            _dbContext.TaskComments.Add(comment);
        }

        // Trong danh sách id, ai có vai trò Admin. Vai trò nằm ở bảng của Identity nên phải JOIN UserRoles với Roles.
        public async Task<HashSet<int>> GetAdminUserIdsAsync(IReadOnlyCollection<int> userIds)
        {
            var adminRoleName = nameof(Role.Admin);
            var adminIds = await (from userRole in _dbContext.UserRoles
                                  join role in _dbContext.Roles on userRole.RoleId equals role.Id
                                  where role.Name == adminRoleName && userIds.Contains(userRole.UserId)
                                  select userRole.UserId).ToListAsync();
            return adminIds.ToHashSet();
        }

        public Task<TaskWatcher?> GetWatcherAsync(int taskId, int userId)
        {
            return _dbContext.TaskWatchers.FirstOrDefaultAsync(w => w.TaskId == taskId && w.UserId == userId);
        }

        // Các nhãn còn hiệu lực theo danh sách id (nhãn đã xóa mềm tự bị loại bởi bộ lọc chung).
        public Task<List<Label>> GetLabelsAsync(IReadOnlyCollection<int> ids)
        {
            return _dbContext.Labels.Where(l => ids.Contains(l.Id)).ToListAsync();
        }

        public void RemoveLabel(TaskLabel label)
        {
            _dbContext.TaskLabels.Remove(label);
        }

        public void AddWatcher(TaskWatcher watcher)
        {
            _dbContext.TaskWatchers.Add(watcher);
        }

        public void RemoveWatcher(TaskWatcher watcher)
        {
            _dbContext.TaskWatchers.Remove(watcher);
        }

        public async Task<(List<TaskHistory> Items, int TotalItems)> GetHistoriesAsync(int taskId, int page, int pageSize)
        {
            var query = _dbContext.TaskHistories.AsNoTracking().Where(h => h.TaskId == taskId);
            var totalItems = await query.CountAsync();
            var items = await query
                .OrderByDescending(h => h.ChangedAt)
                .ThenByDescending(h => h.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(h => h.User)
                .ToListAsync();

            return (items, totalItems);
        }

        public Task<List<AppUser>> GetUsersAsync(IReadOnlyCollection<int> ids)
        {
            return _dbContext.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync();
        }

        public Task<List<Project>> GetProjectsAsync(IReadOnlyCollection<int> ids)
        {
            return _dbContext.Projects.AsNoTracking()
                .Include(p => p.Members)
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();
        }

        public Task<List<ChecklistItem>> GetChecklistAsync(int taskId)
        {
            return _dbContext.ChecklistItems.AsNoTracking()
                .Where(c => c.TaskId == taskId)
                .OrderBy(c => c.SortOrder)
                .ThenBy(c => c.Id)
                .ToListAsync();
        }

        public Task<ChecklistItem?> GetChecklistItemAsync(int taskId, int itemId)
        {
            return _dbContext.ChecklistItems.FirstOrDefaultAsync(c => c.Id == itemId && c.TaskId == taskId);
        }

        public void AddChecklistItem(ChecklistItem item)
        {
            _dbContext.ChecklistItems.Add(item);
        }

        public void RemoveChecklistItem(ChecklistItem item)
        {
            _dbContext.ChecklistItems.Remove(item);
        }

        public Task<AppUser?> GetUserAsync(int id)
        {
            return _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        }

        public Task<Project?> GetProjectAsync(int id)
        {
            return _dbContext.Projects.AsNoTracking()
                .Include(p => p.Members)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public Task<bool> IsMeetingParticipantAsync(int meetingId, int userId)
        {
            return _dbContext.MeetingParticipants.AnyAsync(p => p.MeetingId == meetingId && p.UserId == userId);
        }

        public void Add(WorkTask task)
        {
            _dbContext.Tasks.Add(task);
        }

        public void AddHistory(TaskHistory history)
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
