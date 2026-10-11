using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // POST /tasks/{id}/checklist (FR-TSK-10). BR-TSK-11: mỗi mục 1–200 ký tự
    public class AddChecklistItemRequestDTO
    {
        private string _content = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập nội dung mục checklist")]
        [StringLength(200, ErrorMessage = "Mục checklist tối đa 200 ký tự")]
        public string Content
        {
            get => _content;
            set => _content = (value ?? string.Empty).Trim();
        }
    }
}
