using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Projects;
using MeetingAndTaskManagement_Contracts.DTO.Users;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Projects
{
    // Bộ lọc của SCR-12; giữ nguyên khi chuyển trang
    public class ProjectFilterViewModel
    {
        public string? Keyword { get; set; }
        public ProjectStatus? Status { get; set; }
        public bool Archived { get; set; }
        public int Page { get; set; } = 1;
    }

    public class ProjectListViewModel
    {
        public ProjectFilterViewModel Filter { get; set; } = new();
        public List<ProjectListItemDTO> Projects { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
        // Nút "Tạo dự án" chỉ cho Manager và Admin (SRS 3A)
        public bool CanCreate { get; set; }
    }

    // SCR-13: form tạo / sửa dự án. Quy tắc kiểm tra giống API (BR-PRJ-01, BR-GEN-04); API vẫn kiểm tra lại
    public class ProjectFormViewModel : IValidatableObject
    {
        public int? Id { get; set; }

        // ETag lúc mở form sửa, gửi lại trong If-Match (SRS 9.1)
        public string? ETag { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên dự án")]
        [StringLength(200, MinimumLength = 1, ErrorMessage = "Tên dự án dài 1–200 ký tự")]
        [Display(Name = "Tên dự án")]
        public string Name { get; set; } = string.Empty;

        [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự")]
        [Display(Name = "Mô tả")]
        public string? Description { get; set; }

        [Display(Name = "Ngày bắt đầu")]
        public DateOnly? StartDate { get; set; }

        [Display(Name = "Ngày kết thúc")]
        public DateOnly? EndDate { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (StartDate != null && EndDate != null && EndDate < StartDate)
            {
                yield return new ValidationResult("Ngày kết thúc không được trước ngày bắt đầu", new[] { nameof(EndDate) });
            }
        }
    }

    // SCR-14: chi tiết dự án; ETag dùng cho các nút đổi trạng thái, lưu trữ
    public class ProjectDetailsViewModel
    {
        public ProjectDTO Project { get; set; } = null!;
        public ProjectProgressDTO Progress { get; set; } = new();
        public string ETag { get; set; } = string.Empty;
    }

    // SCR-14 (Members): thành viên hiện tại và kết quả tìm người để thêm
    public class ProjectMembersViewModel
    {
        public ProjectDTO Project { get; set; } = null!;
        public string? Keyword { get; set; }
        public List<UserDTO> Candidates { get; set; } = new();
    }

    public class ProjectMemberConfirmViewModel
    {
        public int ProjectId { get; set; }
        public int UserId { get; set; }
        public string ProjectName { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
    }
}
