using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public class SQLUserRepository : IUserRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLUserRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Tìm người dùng (kèm vai trò) theo từ khóa, phòng ban, vai trò, trạng thái; sắp xếp và phân trang.
        public async Task<(List<UserWithRole> Items, int TotalItems)> SearchAsync(UserSearchCriteria criteria)
        {
            var query = QueryWithRole();

            if (!string.IsNullOrWhiteSpace(criteria.Keyword))
            {
                var keyword = criteria.Keyword.Trim();
                query = query.Where(x => x.User.FullName.Contains(keyword) || (x.User.Email != null && x.User.Email.Contains(keyword)));
            }
            if (criteria.DepartmentId != null)
            {
                query = query.Where(x => x.User.DepartmentId == criteria.DepartmentId);
            }
            if (criteria.Role != null)
            {
                query = query.Where(x => x.Role == criteria.Role);
            }
            if (criteria.IsActive != null)
            {
                query = query.Where(x => x.User.IsActive == criteria.IsActive);
            }
            if (criteria.MustChangePassword != null)
            {
                query = query.Where(x => x.User.MustChangePassword == criteria.MustChangePassword);
            }

            var totalItems = await query.CountAsync();

            var ordered = (criteria.SortBy, criteria.Descending) switch
            {
                (UserSortField.Email, false) => query.OrderBy(x => x.User.Email),
                (UserSortField.Email, true) => query.OrderByDescending(x => x.User.Email),
                (UserSortField.CreatedAt, false) => query.OrderBy(x => x.User.CreatedAt),
                (UserSortField.CreatedAt, true) => query.OrderByDescending(x => x.User.CreatedAt),
                (_, true) => query.OrderByDescending(x => x.User.FullName),
                _ => query.OrderBy(x => x.User.FullName)
            };

            var rows = await ordered
                .ThenBy(x => x.User.Id)
                .Skip((criteria.Page - 1) * criteria.PageSize)
                .Take(criteria.PageSize)
                .ToListAsync();

            return (rows.Select(x => new UserWithRole(x.User, x.Role!)).ToList(), totalItems);
        }

        public async Task<UserWithRole?> GetByIdAsync(int id)
        {
            var row = await QueryWithRole().FirstOrDefaultAsync(x => x.User.Id == id);
            return row == null ? null : new UserWithRole(row.User, row.Role!);
        }

        // Mỗi người dùng đúng một vai trò (BR-AUTH-05)
        public Task<List<string>> GetProjectNamesWhereSoleActiveLeadAsync(int userId)
        {
            return _dbContext.Projects.AsNoTracking()
                .Where(p => !p.IsArchived
                    && p.Members.Any(m => m.UserId == userId && m.ProjectRole == ProjectRole.Lead)
                    && !p.Members.Any(m => m.UserId != userId && m.ProjectRole == ProjectRole.Lead && m.User.IsActive))
                .OrderBy(p => p.Name)
                .Select(p => p.Name)
                .ToListAsync();
        }

        // Nối bảng người dùng với bảng vai trò của Identity (UserRoles, Roles) vì vai trò không nằm trong AppUser. Mỗi người đúng một vai trò nên không bị nhân dòng.
        private IQueryable<UserRow> QueryWithRole()
        {
            return from user in _dbContext.Users.AsNoTracking().Include(u => u.Department)
                   join userRole in _dbContext.UserRoles on user.Id equals userRole.UserId
                   join role in _dbContext.Roles on userRole.RoleId equals role.Id
                   select new UserRow { User = user, Role = role.Name };
        }

        // Dòng tạm gom người dùng và tên vai trò sau khi JOIN.
        private class UserRow
        {
            public AppUser User { get; set; } = null!;
            public string? Role { get; set; }
        }
    }
}
