using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Meetings
{
    // Nhãn tiếng Việt và màu huy hiệu (Bootstrap 5.1: không dùng text-bg-*, dùng bg-* kèm text-dark khi cần)
    public static class MeetingLabels
    {
        // Dòng mô tả một cảnh báo mềm (BR-MTG-04)
        // Lý do bị chặn khi có người đang bận (BR-MTG-04a): "A (09:00 đến 10:30 ...); B (...)"
        public static string BusyPeople(IEnumerable<MeetingAndTaskManagement_Contracts.DTO.Meetings.MeetingWarningDTO> warnings)
        {
            return string.Join("; ", warnings.Select(Warning));
        }

        public static string Warning(MeetingAndTaskManagement_Contracts.DTO.Meetings.MeetingWarningDTO warning)
        {
            if (warning.Code == MeetingAndTaskManagement_Contracts.DTO.Meetings.MeetingWarningCodes.ParticipantBusy)
            {
                var conflict = warning.ConflictStart is { } start && warning.ConflictEnd is { } end ? $" ({VietnamTime.Range(start, end)})" : string.Empty;
                return $"{warning.FullName ?? "Một người tham dự"} đang có cuộc họp khác trong khoảng thời gian này{conflict}";
            }
            if (warning.Code == MeetingAndTaskManagement_Contracts.DTO.Meetings.MeetingWarningCodes.CapacityExceeded)
            {
                return $"Phòng chỉ chứa {warning.Capacity} người nhưng có {warning.ParticipantCount} người tham dự";
            }
            return warning.Code;
        }

        public static string Status(MeetingStatus status) => status switch
        {
            MeetingStatus.Draft => "Nháp",
            MeetingStatus.Scheduled => "Đã lên lịch",
            MeetingStatus.InProgress => "Đang họp",
            MeetingStatus.Closed => "Đã kết thúc",
            MeetingStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };

        public static string StatusBadge(MeetingStatus status) => status switch
        {
            MeetingStatus.Draft => "bg-secondary",
            MeetingStatus.Scheduled => "bg-primary",
            MeetingStatus.InProgress => "bg-success",
            MeetingStatus.Closed => "bg-dark",
            MeetingStatus.Cancelled => "bg-danger",
            _ => "bg-secondary"
        };

        // Nhãn hiển thị theo trạng thái VÀ giờ họp (danh sách và trang chi tiết): thay cho nhãn "Đã lên lịch" chung chung
        public static (string Text, string Badge) Display(MeetingStatus status, DateTime startUtc, DateTime endUtc, DateTime nowUtc)
        {
            switch (status)
            {
                case MeetingStatus.Draft: return ("Nháp", "bg-secondary");
                case MeetingStatus.Cancelled: return ("Đã hủy", "bg-danger");
                case MeetingStatus.Closed: return ("Đã kết thúc", "bg-dark");
                case MeetingStatus.InProgress: return ("Đang diễn ra", "bg-success");
            }
            if (nowUtc > endUtc) { return ("Quá giờ, chưa ai mở", "bg-warning text-dark"); }
            if (startUtc - nowUtc <= TimeSpan.FromHours(24)) { return ("Sắp bắt đầu", "bg-info text-dark"); }
            return ("Chưa diễn ra", "bg-primary");
        }

        public static string Type(MeetingType type) => type switch
        {
            MeetingType.Offline => "Trực tiếp",
            MeetingType.Online => "Trực tuyến",
            MeetingType.Hybrid => "Kết hợp",
            _ => type.ToString()
        };

        public static string Response(ParticipantResponse response) => response switch
        {
            ParticipantResponse.Pending => "Chờ phản hồi",
            ParticipantResponse.Accepted => "Tham gia",
            ParticipantResponse.Declined => "Từ chối",
            ParticipantResponse.Tentative => "Chưa chắc",
            _ => response.ToString()
        };

        public static string ResponseBadge(ParticipantResponse response) => response switch
        {
            ParticipantResponse.Accepted => "bg-success",
            ParticipantResponse.Declined => "bg-danger",
            ParticipantResponse.Tentative => "bg-warning text-dark",
            _ => "bg-light text-dark border"
        };

        public static string AttendanceLabel(MeetingAndTaskManagement_Contracts.Enums.Attendance attendance) => attendance switch
        {
            MeetingAndTaskManagement_Contracts.Enums.Attendance.Present => "Có mặt",
            MeetingAndTaskManagement_Contracts.Enums.Attendance.Absent => "Vắng",
            _ => "Chưa điểm danh"
        };

        public static string Scope(MeetingListScope scope) => scope switch
        {
            MeetingListScope.Upcoming => "Sắp tới",
            MeetingListScope.Past => "Đã qua",
            MeetingListScope.Organized => "Tôi tổ chức",
            MeetingListScope.Invited => "Được mời",
            MeetingListScope.Accepted => "Tham gia",
            MeetingListScope.Declined => "Từ chối",
            MeetingListScope.Drafts => "Nháp",
            MeetingListScope.All => "Tất cả",
            _ => scope.ToString()
        };
    }
}
