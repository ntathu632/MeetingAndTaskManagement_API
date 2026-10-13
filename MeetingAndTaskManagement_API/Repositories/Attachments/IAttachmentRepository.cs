using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Repositories.Attachments
{
    public interface IAttachmentRepository
    {
        // Kèm người tải lên; mới nhất trước. Tệp đã xóa mềm không có trong kết quả
        Task<List<Attachment>> ListAsync(AttachmentEntityType entityType, int entityId);
        // Đếm tệp còn hiệu lực của đối tượng, dùng để chặn vượt số tệp tối đa
        Task<int> CountAsync(AttachmentEntityType entityType, int entityId);
        // Tìm theo Id, null khi không có hoặc đã xóa mềm
        Task<Attachment?> FindAsync(int id);
        // Thêm vào context, chỉ ghi xuống DB khi gọi SaveChangesAsync
        void Add(Attachment attachment);
        Task SaveChangesAsync();
    }
}
