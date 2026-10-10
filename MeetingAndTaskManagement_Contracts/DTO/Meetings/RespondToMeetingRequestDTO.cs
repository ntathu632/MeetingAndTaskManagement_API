using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // PUT /meetings/{id}/response (FR-MTG-06, BR-MTG-09). BR-GEN-04: lời nhắn 0–500 ký tự sau khi bỏ khoảng trắng hai đầu
    public class RespondToMeetingRequestDTO
    {
        private string? _comment;

        // Accepted, Declined hoặc Tentative; không chọn lại Pending được
        [Required(ErrorMessage = "Vui lòng chọn phản hồi")]
        public ParticipantResponse? Response { get; set; }

        [StringLength(500, ErrorMessage = "Lời nhắn tối đa 500 ký tự")]
        public string? Comment
        {
            get => _comment;
            set => _comment = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
