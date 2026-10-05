using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // SCR-24: form tạo / sửa phòng ban. Quy tắc kiểm tra giống API (BR-USR-01, BR-GEN-04); API vẫn kiểm tra lại
    public class DepartmentFormViewModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã phòng ban")]
        [RegularExpression("^[A-Z0-9-]{2,20}$", ErrorMessage = "Mã phòng ban dài 2–20 ký tự, chỉ gồm chữ in hoa, số và dấu gạch ngang")]
        [Display(Name = "Mã phòng ban")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên phòng ban")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên phòng ban dài 2–100 ký tự")]
        [Display(Name = "Tên phòng ban")]
        public string Name { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự")]
        [Display(Name = "Mô tả")]
        public string? Description { get; set; }

        [Display(Name = "Phòng ban cha")]
        public int? ParentId { get; set; }

        [Display(Name = "Trưởng phòng")]
        public int? ManagerId { get; set; }

        // Dữ liệu cho hai ô chọn, không đến từ form
        public List<SelectListItem> ParentOptions { get; set; } = new();
        public List<SelectListItem> ManagerOptions { get; set; } = new();
    }
}
