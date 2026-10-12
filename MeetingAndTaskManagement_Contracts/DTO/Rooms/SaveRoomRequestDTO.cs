using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    // Dùng cho cả tạo (POST) và sửa (PUT) phòng họp. BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class SaveRoomRequestDTO
    {
        private string _name = string.Empty;
        private string? _location;
        private string? _imageFile;

        [Required(ErrorMessage = "Vui lòng nhập tên phòng họp")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên phòng họp dài 2–100 ký tự")]
        public string Name
        {
            get => _name;
            set => _name = value?.Trim() ?? string.Empty;
        }

        [StringLength(200, ErrorMessage = "Vị trí tối đa 200 ký tự")]
        public string? Location
        {
            get => _location;
            set => _location = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        // BR-ROOM-01
        [Range(1, 500, ErrorMessage = "Sức chứa phải từ 1 đến 500")]
        public int Capacity { get; set; }

        // Tên tệp ảnh phòng trong thư mục images/rooms của ứng dụng Web (chỉ chữ, số, dấu chấm, gạch ngang, gạch dưới, đuôi webp/png/jpg/jpeg); bỏ trống thì phòng không có ảnh
        [StringLength(200, ErrorMessage = "Tên tệp ảnh tối đa 200 ký tự")]
        [RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9._-]*\.(webp|png|jpe?g)$", ErrorMessage = "Tên tệp ảnh không hợp lệ")]
        public string? ImageFile
        {
            get => _imageFile;
            set => _imageFile = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        // Chọn từ danh mục thiết bị đang dùng (BR-ROOM-01, BR-ROOM-03)
        public List<int> EquipmentIds { get; set; } = new();
    }
}
