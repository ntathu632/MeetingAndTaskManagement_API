using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Web.Models.Account
{
    // SCR-03: form đổi mật khẩu; ô nhập lại mật khẩu mới chỉ kiểm tra ở MVC, không gửi sang API
    public class ChangePasswordViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới")]
        [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }
}
