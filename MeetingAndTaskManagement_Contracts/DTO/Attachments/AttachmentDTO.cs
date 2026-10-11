using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Attachments
{
    public class AttachmentDTO
    {
        public int Id { get; set; }
        public AttachmentEntityType EntityType { get; set; }
        public int EntityId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public int UploadedBy { get; set; }
        public string UploadedByName { get; set; } = string.Empty;
        public DateTime UploadedAt { get; set; }
        // Người đang xem có xóa được tệp này không (SRS 3B.1, 3B.3)
        public bool CanDelete { get; set; }
    }
}
