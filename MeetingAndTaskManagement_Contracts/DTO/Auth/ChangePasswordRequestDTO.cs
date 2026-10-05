using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Auth
{
    public class ChangePasswordRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
