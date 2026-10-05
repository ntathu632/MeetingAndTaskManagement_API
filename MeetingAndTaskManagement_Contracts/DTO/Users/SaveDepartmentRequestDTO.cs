using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Users
{
    // Dùng cho cả tạo (POST) và sửa (PUT) phòng ban. BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class SaveDepartmentRequestDTO
    {
        private string _code = string.Empty;
        private string _name = string.Empty;
        private string? _description;

        // BR-USR-01
        [Required(ErrorMessage = "Vui lòng nhập mã phòng ban")]
        [RegularExpression("^[A-Z0-9-]{2,20}$", ErrorMessage = "Mã phòng ban dài 2–20 ký tự, chỉ gồm chữ in hoa, số và dấu gạch ngang")]
        public string Code
        {
            get => _code;
            set => _code = value?.Trim() ?? string.Empty;
        }

        [Required(ErrorMessage = "Vui lòng nhập tên phòng ban")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên phòng ban dài 2–100 ký tự")]
        public string Name
        {
            get => _name;
            set => _name = value?.Trim() ?? string.Empty;
        }

        [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự")]
        public string? Description
        {
            get => _description;
            set => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public int? ParentId { get; set; }
        public int? ManagerId { get; set; }
    }
}
