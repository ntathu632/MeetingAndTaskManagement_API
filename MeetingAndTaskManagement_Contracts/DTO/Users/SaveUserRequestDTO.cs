using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // Thông tin Admin sửa được trên tài khoản (PUT /users/{id}); tạo mới dùng CreateUserRequestDTO kế thừa lớp này.
    // BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class SaveUserRequestDTO
    {
        private string _fullName = string.Empty;
        private string _email = string.Empty;
        private string? _phoneNumber;
        private string? _position;

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài 2–100 ký tự")]
        public string FullName
        {
            get => _fullName;
            set => _fullName = value?.Trim() ?? string.Empty;
        }

        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        [StringLength(256, ErrorMessage = "Email tối đa 256 ký tự")]
        public string Email
        {
            get => _email;
            set => _email = value?.Trim() ?? string.Empty;
        }

        // 9–15 chữ số, có thể bắt đầu bằng +
        [RegularExpression(@"^\+?[0-9]{9,15}$", ErrorMessage = "Số điện thoại gồm 9–15 chữ số, có thể bắt đầu bằng +")]
        public string? PhoneNumber
        {
            get => _phoneNumber;
            set => _phoneNumber = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [StringLength(100, ErrorMessage = "Chức danh tối đa 100 ký tự")]
        public string? Position
        {
            get => _position;
            set => _position = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        // Bắt buộc với Member/Manager, Admin có thể không thuộc phòng ban nào (BR-USR-05)
        public int? DepartmentId { get; set; }
    }
}
