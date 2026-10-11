using MeetingAndTaskManagement_API.Models.Domain.Interfaces;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_API.Models.Domain
{
    // Tệp đính kèm của cuộc họp hoặc công việc. Không có khóa ngoại tới đối tượng (đa hình):
    // Service kiểm tra đối tượng tồn tại và quyền trước khi ghi
    public class Attachment : ISoftDeletable
    {
        public int Id { get; set; }
        public AttachmentEntityType EntityType { get; set; }
        public int EntityId { get; set; }
        // Tên gốc, chỉ lưu trong CSDL
        public string FileName { get; set; } = string.Empty;
        // {yyyy}/{MM}/{guid}.{ext} trong App_Data/uploads
        public string StoredPath { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public AttachmentScanStatus ScanStatus { get; set; }
        public int UploadedBy { get; set; }
        public DateTime UploadedAt { get; set; }
        public bool IsDeleted { get; set; }

        public AppUser Uploader { get; set; } = null!;
    }
}
