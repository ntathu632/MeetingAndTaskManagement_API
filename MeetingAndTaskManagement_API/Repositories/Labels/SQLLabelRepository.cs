using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Labels
{
    public class SQLLabelRepository : ILabelRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLLabelRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Nhãn đã xóa mềm bị bộ lọc truy vấn chung loại bỏ
        public Task<List<Label>> GetAllAsync()
        {
            return _dbContext.Labels.AsNoTracking().OrderBy(l => l.Name).ToListAsync();
        }

        public Task<Label?> GetTrackedByIdAsync(int id)
        {
            return _dbContext.Labels.FirstOrDefaultAsync(l => l.Id == id);
        }

        // Tên nhãn đã có chưa (bỏ qua chính nhãn đang sửa).
        public Task<bool> NameExistsAsync(string name, int? excludeId)
        {
            return _dbContext.Labels.AnyAsync(l => l.Name == name && (excludeId == null || l.Id != excludeId));
        }

        public void Add(Label label)
        {
            _dbContext.Labels.Add(label);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
