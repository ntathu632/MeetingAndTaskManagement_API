using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // POST /meetings (FR-MTG-01, 02, 18, 20, 21). BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class CreateMeetingRequestDTO
    {
        private string _title = string.Empty;
        private string? _description;
        private string? _onlineLink;

        public bool IsRoomBooking { get; set; }
        // Chỉ dùng với IsRoomBooking: giữ phòng 30 phút để người đặt hoàn tất thông tin cuộc họp; quá hạn thì tự nhả phòng
        public bool HoldForMeeting { get; set; }
        [Range(1, 500)]
        public int? ExpectedAttendees { get; set; }
        public List<int> BookingEquipmentIds { get; set; } = new();

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề")]
        [StringLength(200, ErrorMessage = "Tiêu đề tối đa 200 ký tự")]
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

        // Giờ UTC (hậu tố Z); BR-MTG-01
        [Required(ErrorMessage = "Vui lòng nhập thời gian bắt đầu")]
        public DateTimeOffset? StartTime { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập thời gian kết thúc")]
        public DateTimeOffset? EndTime { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn hình thức cuộc họp")]
        public MeetingType? Type { get; set; }

        public int? RoomId { get; set; }

        [StringLength(500, ErrorMessage = "Link họp tối đa 500 ký tự")]
        public string? OnlineLink
        {
            get => _onlineLink;
            set => _onlineLink = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        // Bỏ trống thì chủ trì là người tổ chức (BR-MTG-07)
        public int? ChairId { get; set; }
        public int? SecretaryId { get; set; }

        // Gắn cuộc họp với dự án (FR-MTG-23): người gắn phải là thành viên dự án, trừ Admin
        public int? ProjectId { get; set; }

        public bool IsPrivate { get; set; }
        public bool GuestsCanInviteOthers { get; set; } = true;

        [MaxLength(500, ErrorMessage = "Tối đa 500 người tham dự")]
        public List<MeetingParticipantInputDTO> Participants { get; set; } = new();

        // Mời cả phòng ban: thêm thành viên đang hoạt động trực tiếp của phòng ban (BR-MTG-08)
        public List<int> DepartmentIds { get; set; } = new();

        public List<MeetingAgendaItemInputDTO> AgendaItems { get; set; } = new();

        // FR-MTG-14: lặp lại theo BR-MTG-12; không kèm bản nháp
        public MeetingRecurrenceInputDTO? Recurrence { get; set; }

        // true → lưu Nháp: không giữ phòng, không gửi thông báo (FR-MTG-18)
        public bool SaveAsDraft { get; set; }

        // true → lưu dù có cảnh báo mềm (PARTICIPANT_BUSY, CAPACITY_EXCEEDED). BR-MTG-04
        public bool IgnoreWarnings { get; set; }
    }

    public class MeetingParticipantInputDTO
    {
        public int UserId { get; set; }
        public bool IsRequired { get; set; }
    }

    public class MeetingAgendaItemInputDTO
    {
        private string _title = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề mục agenda")]
        [StringLength(200, ErrorMessage = "Tiêu đề mục agenda tối đa 200 ký tự")]
        public string Title
        {
            get => _title;
            set => _title = value?.Trim() ?? string.Empty;
        }

        // Phải là người tham dự (BR-MTG-20)
        public int? PresenterId { get; set; }
    }

    public class MeetingRecurrenceInputDTO
    {
        public string? Rule { get; set; }
    }
}
