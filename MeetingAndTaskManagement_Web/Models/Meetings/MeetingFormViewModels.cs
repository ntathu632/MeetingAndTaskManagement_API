using System.ComponentModel.DataAnnotations;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Meetings
{
    // Một người tham dự đã chọn trong form; FullName chỉ để hiển thị lại khi form bị trả về do lỗi
    public class MeetingParticipantFormItem
    {
        public int UserId { get; set; }
        public bool IsRequired { get; set; }
        public string? FullName { get; set; }
    }

    // SCR-08: dùng chung cho Create và Edit. Thời gian nhập theo giờ Việt Nam (BR-GEN-01), đổi sang UTC khi gửi API
    public class MeetingFormViewModel
    {
        public int? Id { get; set; }
        public string? ETag { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề")]
        [StringLength(200, ErrorMessage = "Tiêu đề tối đa 200 ký tự")]
        [Display(Name = "Tiêu đề")]
        public string Title { get; set; } = string.Empty;

        [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự")]
        [Display(Name = "Mô tả")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập thời gian bắt đầu")]
        [Display(Name = "Bắt đầu")]
        public DateTime? StartLocal { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập thời gian kết thúc")]
        [Display(Name = "Kết thúc")]
        public DateTime? EndLocal { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn hình thức cuộc họp")]
        [Display(Name = "Hình thức")]
        public MeetingType? Type { get; set; } = MeetingType.Offline;

        [Display(Name = "Phòng họp")]
        public int? RoomId { get; set; }

        [StringLength(500, ErrorMessage = "Link họp tối đa 500 ký tự")]
        [Display(Name = "Link họp trực tuyến")]
        public string? OnlineLink { get; set; }

        [Display(Name = "Chủ trì")]
        public int? ChairId { get; set; }
        public string? ChairName { get; set; }

        [Display(Name = "Thư ký")]
        public int? SecretaryId { get; set; }
        public string? SecretaryName { get; set; }

        [Display(Name = "Cuộc họp riêng tư")]
        public bool IsPrivate { get; set; }

        [Display(Name = "Cho phép người tham dự mời thêm")]
        public bool GuestsCanInviteOthers { get; set; } = true;

        [Display(Name = "Dự án")]
        public int? ProjectId { get; set; }
        public string? ProjectName { get; set; }

        // Hoàn tất cuộc họp từ lượt giữ phòng (BR-MTG-22): mã lượt giữ, hạn giữ và tên phòng; giờ và phòng không sửa được
        public int? BookingId { get; set; }
        public DateTime? HoldExpiresAtUtc { get; set; }
        public string? BookingRoomName { get; set; }

        // Người đang tạo cuộc họp (dữ liệu hiển thị, không gửi lên): để báo ngay khi chính họ đang bận ở khung giờ đã chọn
        public int? OrganizerId { get; set; }
        public string? OrganizerName { get; set; }

        public List<MeetingParticipantFormItem> Participants { get; set; } = new();
        public List<int> DepartmentIds { get; set; } = new();
        // Tên phòng ban để vẽ lại ô chọn khi form bị trả về do lỗi (không gửi lên)
        public Dictionary<int, string> DepartmentNames { get; set; } = new();
        public List<string> AgendaTitles { get; set; } = new();

        // "draft" hoặc "send" (nút bấm); chỉ dùng khi tạo mới
        public string? SubmitAction { get; set; }
        public bool IgnoreWarnings { get; set; }

        // FR-MTG-14: quy tắc lặp (RRULE) do bộ dựng ở trình duyệt tạo ra; trống = không lặp. Chỉ dùng khi tạo mới
        public string? RecurrenceRule { get; set; }

        // FR-MTG-15: khi sửa buổi thuộc chuỗi lặp, sửa buổi này hay cả các buổi sau
        public int? SeriesId { get; set; }
        public SeriesScope Scope { get; set; } = SeriesScope.This;

        // Dữ liệu hiển thị, không gửi lên
        public List<RoomOption> RoomOptions { get; set; } = new();
        public List<ProjectOption> ProjectOptions { get; set; } = new();
        public List<MeetingWarningDTO> Warnings { get; set; } = new();
        // Người đang bận ở cuộc họp khác cùng giờ: chặn cứng, không có nút "Vẫn lưu" (BR-MTG-04a)
        public List<MeetingWarningDTO> BusyPeople { get; set; } = new();
        public List<SuggestedRoomDTO> SuggestedRooms { get; set; } = new();
        public bool RoomConflict { get; set; }
        // Các ngày (yyyy-MM-dd) trùng phòng khi tạo chuỗi lặp
        public List<string> ConflictDates { get; set; } = new();
    }

    public record RoomOption(int Id, string Name, int Capacity);

    public record ProjectOption(int Id, string Name);

    // Trang xác nhận cảnh báo mềm (BR-MTG-04): liệt kê cảnh báo, "Vẫn gửi" gửi lại chính các trường này với ignoreWarnings = true
    public class MeetingWarningsViewModel
    {
        public string Action { get; set; } = string.Empty;
        public string Heading { get; set; } = string.Empty;
        public string ConfirmLabel { get; set; } = "Vẫn gửi";
        public string BackUrl { get; set; } = "/";
        public int MeetingId { get; set; }
        public List<MeetingWarningDTO> Warnings { get; set; } = new();
        // Các trường cần gửi lại (tên -> các giá trị)
        public List<KeyValuePair<string, string>> Fields { get; set; } = new();
    }
}
