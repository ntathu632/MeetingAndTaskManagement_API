using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Web.Models.Account
{
    // SCR-02: đặt mật khẩu mới từ liên kết trong email (FR-AUTH-04); ô nhập lại chỉ kiểm tra ở MVC, không gửi sang API
    public class ResetPasswordViewModel
    {
        [Required]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới")]
        [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }
}
