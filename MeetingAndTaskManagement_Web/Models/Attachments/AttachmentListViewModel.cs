using MeetingAndTaskManagement_Contracts.DTO.Attachments;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Attachments
{
    // Dữ liệu cho partial _AttachmentList (SRS 9.1): dùng chung cho tài liệu của cuộc họp và tệp của công việc
    public class AttachmentListViewModel
    {
        public AttachmentEntityType EntityType { get; set; }
        public int EntityId { get; set; }
        public AttachmentListDTO List { get; set; } = new();
        // Trang để quay lại sau khi tải lên hoặc xóa
        public string ReturnUrl { get; set; } = "/";
    }

    public static class AttachmentLabels
    {
        public static string Size(long bytes) => bytes switch
        {
            < 1024 => $"{bytes} B",
            < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
            _ => $"{bytes / (1024.0 * 1024.0):0.#} MB"
        };
    }
}
