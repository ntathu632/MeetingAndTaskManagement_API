using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // POST /users (FR-USR-01)
    public class CreateUserRequestDTO : SaveUserRequestDTO
    {
        // Admin, Manager hoặc Member
        [Required(ErrorMessage = "Vui lòng chọn vai trò")]
        public string Role { get; set; } = string.Empty;
    }
}
