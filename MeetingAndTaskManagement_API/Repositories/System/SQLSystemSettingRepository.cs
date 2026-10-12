using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.System
{
    public class SQLSystemSettingRepository : ISystemSettingRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLSystemSettingRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public Task<List<SystemSetting>> GetAllAsync()
        {
            return _dbContext.SystemSettings.AsNoTracking().ToListAsync();
        }

        public Task<List<SystemSetting>> GetAllTrackedAsync()
        {
            return _dbContext.SystemSettings.ToListAsync();
        }

        public void Add(SystemSetting setting)
        {
            _dbContext.SystemSettings.Add(setting);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
