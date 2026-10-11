namespace MeetingAndTaskManagement_Contracts.DTO.Attachments
{
    // GET /attachments (endpoint 94)
    public class AttachmentListDTO
    {
        public List<AttachmentDTO> Items { get; set; } = new();
        // Người đang xem có tải lên được không, để giao diện ẩn hoặc hiện nút tải lên
        public bool CanUpload { get; set; }
        public int MaxFiles { get; set; }
        public long MaxFileBytes { get; set; }
    }
}
