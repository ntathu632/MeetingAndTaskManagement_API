using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.DTO.Rooms;
using MeetingAndTaskManagement_Web.Models.Meetings;

namespace MeetingAndTaskManagement_Web.Models.Rooms
{
    public class RoomBookingFormViewModel
    {
        public int? Id { get; set; }
        public string? ETag { get; set; }
        [Required(ErrorMessage = "Vui lòng chọn phòng")]
        public int? RoomId { get; set; }
        [Required(ErrorMessage = "Vui lòng nhập tên hoặc mục đích sử dụng")]
        [StringLength(200)]
        [Display(Name = "Tên hoặc mục đích sử dụng")]
        public string Title { get; set; } = string.Empty;
        [StringLength(4000)]
        [Display(Name = "Ghi chú")]
        public string? Description { get; set; }
        [Required(ErrorMessage = "Vui lòng nhập giờ bắt đầu")]
        [Display(Name = "Bắt đầu")]
        public DateTime? StartLocal { get; set; }
        [Required(ErrorMessage = "Vui lòng nhập giờ kết thúc")]
        [Display(Name = "Kết thúc")]
        public DateTime? EndLocal { get; set; }
        [Range(1, 500, ErrorMessage = "Số người dự kiến từ 1 đến 500")]
        [Display(Name = "Số người dự kiến")]
        public int? ExpectedAttendees { get; set; }
        public List<int> EquipmentIds { get; set; } = new();
        public List<MeetingParticipantFormItem> Participants { get; set; } = new();
        public bool IgnoreWarnings { get; set; }
        // Lượt giữ phòng đang chờ hoàn tất của chính người đặt: phải hoàn tất hoặc hủy trước khi giữ phòng khác (BR-MTG-22)
        public MeetingHoldDTO? PendingHold { get; set; }
        public bool IsPrivate { get; set; }
        public RoomDTO? Room { get; set; }
        public List<RoomDTO> RoomOptions { get; set; } = new();
        public List<MeetingWarningDTO> Warnings { get; set; } = new();
        public List<SuggestedRoomDTO> SuggestedRooms { get; set; } = new();
    }
}
