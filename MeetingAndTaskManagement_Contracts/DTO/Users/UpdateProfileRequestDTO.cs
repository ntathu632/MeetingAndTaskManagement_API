using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // PUT /profile (FR-AUTH-08): người dùng chỉ sửa họ tên, số điện thoại, chức danh của mình.
    // Email, phòng ban, vai trò do Admin quản lý (FR-USR-02). BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class UpdateProfileRequestDTO
    {
        private string _fullName = string.Empty;
        private string? _phoneNumber;
        private string? _position;

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Họ tên dài 2–100 ký tự")]
        public string FullName
        {
            get => _fullName;
            set => _fullName = value?.Trim() ?? string.Empty;
        }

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
    }
}
