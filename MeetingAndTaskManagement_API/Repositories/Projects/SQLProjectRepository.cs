using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_API.Repositories.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Projects
{
    public class SQLProjectRepository : IProjectRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLProjectRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<(List<ProjectListRow> Items, int TotalItems)> SearchAsync(ProjectSearchCriteria criteria)
        {
            var query = _dbContext.Projects.AsNoTracking()
                .Where(p => p.IsArchived == criteria.Archived);

            if (!criteria.IsAdmin)
            {
                query = query.Where(p => p.Members.Any(m => m.UserId == criteria.UserId));
            }
            if (criteria.Status != null)
            {
                query = query.Where(p => p.Status == criteria.Status);
            }
            if (!string.IsNullOrWhiteSpace(criteria.Keyword))
            {
                var keyword = criteria.Keyword.Trim();
                query = query.Where(p => p.Name.Contains(keyword));
            }

            var totalItems = await query.CountAsync();

            var ordered = criteria.SortBy switch
            {
                ProjectSortField.StartDate => criteria.Descending ? query.OrderByDescending(p => p.StartDate) : query.OrderBy(p => p.StartDate),
                ProjectSortField.EndDate => criteria.Descending ? query.OrderByDescending(p => p.EndDate) : query.OrderBy(p => p.EndDate),
                _ => criteria.Descending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name)
            };

            var items = await ordered
                .ThenBy(p => p.Id)
                .Skip((criteria.Page - 1) * criteria.PageSize)
                .Take(criteria.PageSize)
                .Select(p => new ProjectListRow(p, p.Members.Count))
                .ToListAsync();

            return (items, totalItems);
        }

        public Task<Project?> GetByIdAsync(int id)
        {
            return _dbContext.Projects.AsNoTracking()
                .Include(p => p.Owner)
                .Include(p => p.Members).ThenInclude(m => m.User)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public Task<Project?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Projects
                .Include(p => p.Members).ThenInclude(m => m.User)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public Task<List<AppUser>> GetUsersByIdsAsync(IReadOnlyCollection<int> ids)
        {
            return _dbContext.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync();
        }

        public Task<bool> HasOpenTasksAssignedToAsync(int projectId, int userId)
        {
            return _dbContext.Tasks.AnyAsync(t => t.ProjectId == projectId
                && t.AssigneeId == userId
                && t.Status != WorkTaskStatus.Done
                && t.Status != WorkTaskStatus.Cancelled);
        }

        public async Task<Dictionary<WorkTaskStatus, int>> CountTasksByStatusAsync(int projectId)
        {
            var counts = await _dbContext.Tasks.AsNoTracking()
                .Where(t => t.ProjectId == projectId)
                .GroupBy(t => t.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();
            return counts.ToDictionary(c => c.Status, c => c.Count);
        }

        public void Add(Project project)
        {
            _dbContext.Projects.Add(project);
        }

        public void RemoveMember(ProjectMember member)
        {
            _dbContext.ProjectMembers.Remove(member);
        }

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
