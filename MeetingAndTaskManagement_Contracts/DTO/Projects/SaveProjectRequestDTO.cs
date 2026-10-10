using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    // Dùng cho cả tạo (POST) và sửa (PUT) dự án. BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class SaveProjectRequestDTO
    {
        private string _name = string.Empty;
        private string? _description;

        [Required(ErrorMessage = "Vui lòng nhập tên dự án")]
        [StringLength(200, MinimumLength = 1, ErrorMessage = "Tên dự án dài 1–200 ký tự")]
        public string Name
        {
            get => _name;
            set => _name = value?.Trim() ?? string.Empty;
        }

        [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự")]
        public string? Description
        {
            get => _description;
            set => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public DateOnly? StartDate { get; set; }

        // BR-PRJ-01: không được trước ngày bắt đầu; Service kiểm tra
        public DateOnly? EndDate { get; set; }
    }
}
