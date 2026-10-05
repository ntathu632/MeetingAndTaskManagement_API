using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // PUT /users/{id}/role (FR-USR-04)
    public class ChangeRoleRequestDTO
    {
        // Admin, Manager hoặc Member
        [Required(ErrorMessage = "Vui lòng chọn vai trò")]
        public string Role { get; set; } = string.Empty;
    }
}
