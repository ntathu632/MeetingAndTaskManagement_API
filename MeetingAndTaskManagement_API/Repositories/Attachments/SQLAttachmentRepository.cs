using MeetingAndTaskManagement_API.Data;
using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Repositories.Attachments
{
    public class SQLAttachmentRepository : IAttachmentRepository
    {
        private readonly AppDbContext _dbContext;

        public SQLAttachmentRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // Tệp đính kèm của một đối tượng (cuộc họp hoặc công việc), mới nhất trước, kèm người tải lên.
        public Task<List<Attachment>> ListAsync(AttachmentEntityType entityType, int entityId)
        {
            return _dbContext.Attachments.AsNoTracking()
                .Include(a => a.Uploader)
                .Where(a => a.EntityType == entityType && a.EntityId == entityId)
                .OrderByDescending(a => a.UploadedAt)
                .ThenByDescending(a => a.Id)
                .ToListAsync();
        }

        // Số tệp hiện có, để kiểm tra giới hạn số tệp mỗi mục.
        public Task<int> CountAsync(AttachmentEntityType entityType, int entityId)
        {
            return _dbContext.Attachments.CountAsync(a => a.EntityType == entityType && a.EntityId == entityId);
        }

        public Task<Attachment?> FindAsync(int id)
        {
            return _dbContext.Attachments.Include(a => a.Uploader).FirstOrDefaultAsync(a => a.Id == id);
        }

        public void Add(Attachment attachment)
        {
            _dbContext.Attachments.Add(attachment);
        }

        public Task SaveChangesAsync()
        {
            return _dbContext.SaveChangesAsync();
        }
    }
}
