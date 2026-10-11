using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Minutes;

namespace MeetingAndTaskManagement_Web.Models.Minutes
{
    // SCR-10: soạn biên bản (FR-MIN-01, BR-MIN-01)
    public class MinutesEditViewModel
    {
        public int MeetingId { get; set; }
        public string MeetingTitle { get; set; } = string.Empty;

        // null khi chưa có biên bản (lần lưu đầu dùng If-None-Match: *)
        public string? ETag { get; set; }

        [Display(Name = "Nội dung biên bản")]
        public string? Content { get; set; }

        [StringLength(4000, ErrorMessage = "Kết luận tối đa 4.000 ký tự")]
        [Display(Name = "Kết luận")]
        public string? Conclusion { get; set; }

        // Có người khác vừa lưu: giữ nội dung đang soạn và cho xem bản mới nhất để tự gộp (SRS 9.1)
        public MinutesDTO? LatestFromServer { get; set; }
    }
}
