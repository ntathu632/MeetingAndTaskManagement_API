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
    }
}
