using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Auth
{
    // POST /auth/reset-password (FR-AUTH-04): token trong email, hết hạn sau 30 phút và chỉ dùng được một lần
    public class ResetPasswordRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Liên kết đặt lại mật khẩu không hợp lệ")]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
