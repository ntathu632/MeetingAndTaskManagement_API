using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // PUT /meetings/{id}/agenda-items/{itemId} (FR-MTG-20, BR-MTG-20). BR-GEN-04: tiêu đề 1–200 ký tự sau khi bỏ khoảng trắng hai đầu
    public class UpdateAgendaItemRequestDTO
    {
        private string _title = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề mục agenda")]
        [StringLength(200, ErrorMessage = "Tiêu đề mục agenda tối đa 200 ký tự")]
        public string Title
        {
            get => _title;
            set => _title = value?.Trim() ?? string.Empty;
        }

        // Bỏ trống = không có người trình bày; phải là người tham dự
        public int? PresenterId { get; set; }

        // Bỏ trống = giữ nguyên vị trí. Kiểu số thực để chèn giữa hai mục mà không phải đánh số lại
        public double? SortOrder { get; set; }

        // Bỏ trống = giữ nguyên. Chỉ chủ trì và thư ký đổi được, và chỉ khi cuộc họp đang diễn ra
        public bool? IsDiscussed { get; set; }
    }
}
