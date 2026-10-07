using System.ComponentModel.DataAnnotations;

namespace MeetingAndTaskManagement_Contracts.DTO.Rooms
{
    // Dùng cho cả thêm (POST) và sửa tên (PUT) thiết bị. BR-GEN-04, BR-ROOM-03: tên 2–100 ký tự sau khi bỏ khoảng trắng hai đầu
    public class SaveEquipmentRequestDTO
    {
        private string _name = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên thiết bị")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Tên thiết bị dài 2–100 ký tự")]
        public string Name
        {
            get => _name;
            set => _name = value?.Trim() ?? string.Empty;
        }
    }
}
