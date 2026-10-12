using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Meetings
{
    // GET /meetings (FR-MTG-10). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class MeetingQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public bool IsRoomBooking { get; set; }
        public MeetingListScope Scope { get; set; } = MeetingListScope.Upcoming;
        // Ngày (UTC) bắt đầu khoảng lọc theo giờ bắt đầu cuộc họp, gồm cả ngày này
        public DateTime? From { get; set; }
        // Ngày (UTC) kết thúc khoảng lọc, gồm cả ngày này
        public DateTime? To { get; set; }
        public MeetingStatus? Status { get; set; }
        public string? Keyword { get; set; }
        // Chỉ cuộc họp thuộc dự án này; thành viên dự án xem được cả những cuộc họp họ không tham dự (trừ Nháp và Riêng tư)
        public int? ProjectId { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
        // startTime | title
        public string SortBy { get; set; } = "startTime";
    }
}
