using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // SCR-26: form thêm / sửa nhãn. Quy tắc kiểm tra giống API (FR-TSK-15, BR-GEN-04); API vẫn kiểm tra lại
    public class LabelFormViewModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên nhãn")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên nhãn dài 2–100 ký tự")]
        [Display(Name = "Tên nhãn")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn màu")]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Màu phải có dạng #RRGGBB")]
        [Display(Name = "Màu")]
        public string Color { get; set; } = "#0D6EFD";
    }
}
