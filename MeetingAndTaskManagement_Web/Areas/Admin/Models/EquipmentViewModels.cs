using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    // SCR-30: form thêm / sửa tên thiết bị. Quy tắc kiểm tra giống API (BR-ROOM-03, BR-GEN-04); API vẫn kiểm tra lại
    public class EquipmentFormViewModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên thiết bị")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên thiết bị dài 2–100 ký tự")]
        [Display(Name = "Tên thiết bị")]
        public string Name { get; set; } = string.Empty;
    }

    public class EquipmentActionConfirmViewModel
    {
        public int EquipmentId { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
        public string Heading { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string ButtonText { get; set; } = string.Empty;
        public string ButtonClass { get; set; } = "btn-warning";
        public string PostAction { get; set; } = string.Empty;
    }
}
