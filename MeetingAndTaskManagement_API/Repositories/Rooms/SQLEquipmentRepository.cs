using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Rooms
{
    public class SQLEquipmentRepository : IEquipmentRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLEquipmentRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Danh sách thiết bị theo tên. includeInactive = false thì ẩn thiết bị đã ngừng dùng.
        public Task<List<Equipment>> GetAllAsync(bool includeInactive)
        {
            return _dbContext.Equipment.AsNoTracking()
                .Where(e => includeInactive || e.IsActive)
                .OrderBy(e => e.Name)
                .ToListAsync();
        }

        public Task<Equipment?> GetByIdAsync(int id)
        {
            return _dbContext.Equipment.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
        }

        public Task<Equipment?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Equipment.FirstOrDefaultAsync(e => e.Id == id);
        }

        // Tên thiết bị đã tồn tại chưa (bỏ qua chính nó khi sửa).
        public Task<bool> NameExistsAsync(string name, int? excludeId)
        {
            return _dbContext.Equipment.AnyAsync(e => e.Name == name && (excludeId == null || e.Id != excludeId));
        }

        public void Add(Equipment equipment)
        {
            _dbContext.Equipment.Add(equipment);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
