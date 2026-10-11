using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // POST /tasks/{id}/comments, PUT /tasks/{id}/comments/{commentId} (FR-TSK-11). BR-TSK-10: 1–5.000 ký tự, văn bản thường
    public class SaveTaskCommentRequestDTO
    {
        public const int MaxContentLength = 5000;

        private string _content = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập nội dung bình luận")]
        [StringLength(MaxContentLength, ErrorMessage = "Bình luận tối đa 5.000 ký tự")]
        public string Content
        {
            get => _content;
            set => _content = (value ?? string.Empty).Trim();
        }

        // Người được nhắc tên; người không xem được công việc bị bỏ qua (BR-TSK-10)
        public List<int> MentionedUserIds { get; set; } = new();
    }
}
