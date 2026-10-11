using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Auth
{
    // POST /auth/forgot-password (FR-AUTH-04): luôn trả 200 dù email có tồn tại hay không
    public class ForgotPasswordRequestDTO
    {
        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;
    }
}
