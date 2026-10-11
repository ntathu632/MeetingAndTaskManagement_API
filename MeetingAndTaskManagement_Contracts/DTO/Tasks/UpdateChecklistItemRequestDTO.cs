using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // PUT /tasks/{id}/checklist/{itemId} (FR-TSK-10): sửa nội dung, đánh dấu xong, đổi thứ tự
    public class UpdateChecklistItemRequestDTO
    {
        private string _content = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập nội dung mục checklist")]
        [StringLength(200, ErrorMessage = "Mục checklist tối đa 200 ký tự")]
        public string Content
        {
            get => _content;
            set => _content = (value ?? string.Empty).Trim();
        }

        public bool IsDone { get; set; }

        // Bỏ trống thì giữ thứ tự hiện tại
        public double? SortOrder { get; set; }
    }
}
