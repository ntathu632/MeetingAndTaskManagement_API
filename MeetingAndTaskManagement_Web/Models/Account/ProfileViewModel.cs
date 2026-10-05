using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Web.Models.Account
{
    // SCR-04: hồ sơ cá nhân. Chỉ ba trường đầu sửa được; email, phòng ban, vai trò do Admin quản lý (FR-USR-02)
    public class ProfileViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài 2–100 ký tự")]
        [Display(Name = "Họ tên")]
        public string FullName { get; set; } = string.Empty;

        [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "Số điện thoại gồm 9–15 chữ số, có thể bắt đầu bằng +")]
        [Display(Name = "Số điện thoại")]
        public string? PhoneNumber { get; set; }

        [StringLength(100, ErrorMessage = "Chức danh tối đa 100 ký tự")]
        [Display(Name = "Chức danh")]
        public string? Position { get; set; }

        // Chỉ hiển thị, không nhận từ form
        public int Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? DepartmentName { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public bool HasAvatar { get; set; }
    }
}
