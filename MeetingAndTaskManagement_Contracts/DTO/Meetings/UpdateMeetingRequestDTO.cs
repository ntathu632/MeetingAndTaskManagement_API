using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // PUT /meetings/{id} (FR-MTG-07, 21): thay toàn bộ thông tin chung của cuộc họp.
    // Người tham dự và agenda có endpoint riêng nên không nằm ở đây. BR-GEN-04: độ dài tính sau khi bỏ khoảng trắng hai đầu
    public class UpdateMeetingRequestDTO
    {
        private string _title = string.Empty;
        private string? _description;
        private string? _onlineLink;

        [Range(1, 500)]
        public int? ExpectedAttendees { get; set; }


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

        [Required(ErrorMessage = "Vui lòng chọn chủ trì")]
        public int? ChairId { get; set; }

        // Bỏ trống = không có thư ký; người cũ vẫn là người tham dự (BR-MTG-07)
        public int? SecretaryId { get; set; }

        // Gắn / đổi / bỏ dự án (FR-MTG-23); chỉ kiểm tra khi giá trị thay đổi
        public int? ProjectId { get; set; }

        public bool IsPrivate { get; set; }
        public bool GuestsCanInviteOthers { get; set; } = true;

        // true → lưu dù có cảnh báo mềm khi đổi thời gian, phòng hoặc thêm người qua chủ trì / thư ký (BR-MTG-04)
        public bool IgnoreWarnings { get; set; }
    }
}
