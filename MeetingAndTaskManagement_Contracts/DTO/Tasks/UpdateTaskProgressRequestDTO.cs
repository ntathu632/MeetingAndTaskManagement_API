using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // PATCH /tasks/{id}/progress (FR-TSK-06)
    public class UpdateTaskProgressRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng nhập tiến độ")]
        [Range(0, 100, ErrorMessage = "Tiến độ từ 0 đến 100")]
        public int? Progress { get; set; }
    }
}
