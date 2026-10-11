using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Attachments
{
    public interface IAttachmentRepository
    {
        // Kèm người tải lên; mới nhất trước. Tệp đã xóa mềm không có trong kết quả
        Task<List<Attachment>> ListAsync(AttachmentEntityType entityType, int entityId);
        Task<int> CountAsync(AttachmentEntityType entityType, int entityId);
        Task<Attachment?> FindAsync(int id);
        void Add(Attachment attachment);
        Task SaveChangesAsync();
    }
}
