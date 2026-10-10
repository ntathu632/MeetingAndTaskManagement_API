using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    // PATCH /projects/{id}/status (FR-PRJ-03)
    public class ChangeProjectStatusRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng chọn trạng thái")]
        public ProjectStatus? Status { get; set; }
    }
}
