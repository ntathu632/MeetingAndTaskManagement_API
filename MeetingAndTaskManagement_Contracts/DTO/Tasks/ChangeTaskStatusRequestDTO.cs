using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // PATCH /tasks/{id}/status (FR-TSK-04). BR-GEN-04: lý do 1–500 ký tự, bắt buộc khi hủy hoặc mở lại công việc đã xong
    public class ChangeTaskStatusRequestDTO
    {
        private string? _reason;

        [Required(ErrorMessage = "Vui lòng chọn trạng thái")]
        public WorkTaskStatus? Status { get; set; }

        [StringLength(500, ErrorMessage = "Lý do tối đa 500 ký tự")]
        public string? Reason
        {
            get => _reason;
            set => _reason = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
