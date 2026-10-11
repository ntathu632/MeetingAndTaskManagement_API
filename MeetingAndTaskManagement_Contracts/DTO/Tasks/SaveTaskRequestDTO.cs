using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Tasks
{
    // Dùng cho cả tạo (POST) và sửa (PUT) công việc. BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu.
    // Người theo dõi và nhãn (FR-TSK-01) làm cùng FR-TSK-12 và FR-TSK-15
    public class SaveTaskRequestDTO
    {
        private string _title = string.Empty;
        private string? _description;

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề công việc")]
        [StringLength(200, MinimumLength = 1, ErrorMessage = "Tiêu đề dài 1–200 ký tự")]
        public string Title
        {
            get => _title;
            set => _title = value?.Trim() ?? string.Empty;
        }

        [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự")]
        public string? Description
        {
            get => _description;
            set => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        // Công việc có thể không thuộc dự án nào
        public int? ProjectId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn người được giao")]
        public int? AssigneeId { get; set; }

        // BR-TSK-04: không bắt buộc; có cả hai thì ngày bắt đầu không sau hạn chót
        public DateOnly? StartDate { get; set; }
        public DateOnly? DueDate { get; set; }

        public TaskPriority Priority { get; set; } = TaskPriority.Medium;

        // BR-TSK-08: chỉ bật được khi người được giao khác người giao
        public bool RequireApproval { get; set; }
    }
}
