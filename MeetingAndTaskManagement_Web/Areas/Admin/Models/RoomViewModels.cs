using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Web.Models;

namespace MeetingAndTaskManagement_Web.Areas.Admin.Models
{
    public class RoomFilterViewModel
    {
        public string? Keyword { get; set; }

        // "active" | "inactive" | rỗng = tất cả
        public string? Status { get; set; }
        public int Page { get; set; } = 1;
    }

    public class RoomListViewModel
    {
        public RoomFilterViewModel Filter { get; set; } = new();
        public List<RoomDTO> Rooms { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
        public int TotalItems { get; set; }
    }

    // Một ô tick thiết bị trên form; IsActive = false chỉ xuất hiện khi phòng đã được gán thiết bị đó từ trước (BR-ROOM-03)
    public class EquipmentOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    // SCR-25: form tạo / sửa phòng họp. Quy tắc kiểm tra giống API (BR-ROOM-01, BR-GEN-04); API vẫn kiểm tra lại
    public class RoomFormViewModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên phòng họp")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên phòng họp dài 2–100 ký tự")]
        [Display(Name = "Tên phòng họp")]
        public string Name { get; set; } = string.Empty;

        [StringLength(200, ErrorMessage = "Vị trí tối đa 200 ký tự")]
        [Display(Name = "Vị trí")]
        public string? Location { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập sức chứa")]
        [Range(1, 500, ErrorMessage = "Sức chứa phải từ 1 đến 500")]
        [Display(Name = "Sức chứa (người)")]
        public int? Capacity { get; set; }

        // Tên tệp ảnh trong images/rooms; bỏ trống là phòng không có ảnh
        [Display(Name = "Ảnh phòng")]
        public string? ImageFile { get; set; }

        public List<int> SelectedEquipmentIds { get; set; } = new();

        // Dữ liệu cho các ô tick, không đến từ form
        public List<EquipmentOption> EquipmentOptions { get; set; } = new();
        // Các tệp ảnh có sẵn trong images/rooms
        public List<string> ImageOptions { get; set; } = new();
    }

    public class RoomActionConfirmViewModel
    {
        public int RoomId { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public string Heading { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string ButtonText { get; set; } = string.Empty;
        public string ButtonClass { get; set; } = "btn-danger";
        public string PostAction { get; set; } = string.Empty;
    }
}
