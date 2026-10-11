using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Services.Attachments
{
    // Quyền của một người với tệp đính kèm của một đối tượng cụ thể
    public record AttachmentPermissions(bool CanUpload, bool CanDeleteAny);

    // Mỗi loại đối tượng có tệp đính kèm (cuộc họp, công việc) tự cho biết ai xem, tải lên, xóa được tệp (SRS 3B.1, 3B.3),
    // để AttachmentService dùng chung cho mọi loại mà không biết quy tắc riêng của từng loại
    public interface IAttachmentTarget
    {
        AttachmentEntityType EntityType { get; }

        // Trả null khi đối tượng không tồn tại hoặc người dùng không xem được (404)
        Task<AttachmentPermissions?> GetPermissionsAsync(int entityId, int userId, bool isAdmin);
    }
}
