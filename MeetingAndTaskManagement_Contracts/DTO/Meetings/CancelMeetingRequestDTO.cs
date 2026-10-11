using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // POST /meetings/{id}/cancel (FR-MTG-08). BR-GEN-04: lý do 1–500 ký tự sau khi bỏ khoảng trắng hai đầu.
    // scope (BR-MTG-13) chỉ có nghĩa với buổi thuộc chuỗi lặp; mặc định chỉ hủy buổi này
    public class CancelMeetingRequestDTO
    {
        private string _reason = string.Empty;

        public SeriesScope Scope { get; set; } = SeriesScope.This;

        [Required(ErrorMessage = "Vui lòng nhập lý do hủy")]
        [StringLength(500, ErrorMessage = "Lý do hủy tối đa 500 ký tự")]
        public string Reason
        {
            get => _reason;
            set => _reason = value?.Trim() ?? string.Empty;
        }
    }
}
