using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Users
{
    public class SQLDepartmentRepository : IDepartmentRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLDepartmentRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<List<Department>> GetAllAsync()
        {
            return _dbContext.Departments.AsNoTracking().ToListAsync();
        }

        public Task<List<Department>> GetAllWithManagersAsync()
        {
            return _dbContext.Departments.AsNoTracking().Include(d => d.Manager).ToListAsync();
        }

        public Task<Department?> GetByIdAsync(int id)
        {
            return _dbContext.Departments.AsNoTracking()
                .Include(d => d.Parent)
                .Include(d => d.Manager)
                .FirstOrDefaultAsync(d => d.Id == id);
        }

        public Task<Department?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Departments.FirstOrDefaultAsync(d => d.Id == id);
        }

        public Task<List<Department>> GetTrackedByManagerIdAsync(int userId)
        {
            return _dbContext.Departments.Where(d => d.ManagerId == userId).ToListAsync();
        }

        public Task<bool> CodeExistsAsync(string code, int? excludeId)
        {
            return _dbContext.Departments.AnyAsync(d => d.Code == code && (excludeId == null || d.Id != excludeId));
        }

        public Task<bool> HasChildrenAsync(int id)
        {
            return _dbContext.Departments.AnyAsync(d => d.ParentId == id);
        }

        public Task<bool> HasActiveMembersAsync(int id)
        {
            return _dbContext.Users.AnyAsync(u => u.DepartmentId == id && u.IsActive);
        }

        public Task<AppUser?> GetUserAsync(int userId)
        {
            return _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        }

        public void Add(Department department)
        {
            _dbContext.Departments.Add(department);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }

        // Chỉ thành viên trực tiếp của phòng ban, không gồm phòng ban con
        public Task<List<AppUser>> GetMembersAsync(int departmentId, bool includeInactive)
        {
            return _dbContext.Users.AsNoTracking()
                .Where(u => u.DepartmentId == departmentId && (includeInactive || u.IsActive))
                .OrderBy(u => u.FullName)
                .ToListAsync();
        }
    }
}
