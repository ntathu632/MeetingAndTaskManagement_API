using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Attachments
{
    public record AttachmentDownload(Stream Content, string FileName, string ContentType);

    public interface IAttachmentService
    {
        // FR-MIN-07, FR-TSK-13: người xem được đối tượng thì xem được danh sách; không xem được → NOT_FOUND
        Task<AttachmentListDTO> ListAsync(AttachmentEntityType entityType, int entityId, int userId, bool isAdmin);

        // BR-FILE-01: kiểm tra loại, dung lượng, chữ ký đầu tệp và số tệp tối đa trước khi lưu
        Task<AttachmentDTO> UploadAsync(AttachmentEntityType entityType, int entityId, string fileName, string? contentType,
            long length, Stream content, int userId, bool isAdmin);

        // Luôn qua API có kiểm tra quyền (BR-FILE-01)
        Task<AttachmentDownload> DownloadAsync(int id, int userId, bool isAdmin);

        // Xóa mềm (SRS endpoint 97)
        Task DeleteAsync(int id, int userId, bool isAdmin);
    }
}
