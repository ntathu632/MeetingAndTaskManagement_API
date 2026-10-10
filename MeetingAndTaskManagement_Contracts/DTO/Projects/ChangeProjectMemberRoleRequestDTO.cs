using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    // PUT /projects/{id}/members/{userId} (FR-PRJ-04)
    public class ChangeProjectMemberRoleRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng chọn vai trò trong dự án")]
        public ProjectRole? ProjectRole { get; set; }
    }
}
