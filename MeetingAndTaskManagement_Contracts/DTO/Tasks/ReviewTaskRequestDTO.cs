using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // POST /tasks/{id}/review (FR-TSK-05). BR-GEN-04: ghi chú 1–500 ký tự, bắt buộc khi trả lại
    public class ReviewTaskRequestDTO
    {
        private string? _note;

        [Required(ErrorMessage = "Vui lòng chọn chấp nhận hoặc trả lại")]
        public bool? Approved { get; set; }

        [StringLength(500, ErrorMessage = "Ghi chú tối đa 500 ký tự")]
        public string? Note
        {
            get => _note;
            set => _note = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
