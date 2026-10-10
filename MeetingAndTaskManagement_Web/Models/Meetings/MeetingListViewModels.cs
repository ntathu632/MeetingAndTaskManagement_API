using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Meetings
{
    // Bộ lọc của SCR-07; giữ nguyên khi chuyển tab và chuyển trang
    public class MeetingFilterViewModel
    {
        public MeetingListScope Scope { get; set; } = MeetingListScope.Upcoming;
        public string? Keyword { get; set; }
        public MeetingStatus? Status { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int Page { get; set; } = 1;
    }

    public class MeetingListViewModel
    {
        public MeetingFilterViewModel Filter { get; set; } = new();
        public List<MeetingListItemDTO> Meetings { get; set; } = new();
        public PaginationViewModel Pagination { get; set; } = null!;
        // Tab "Tất cả" chỉ Admin có (FR-MTG-10)
        public bool IsAdmin { get; set; }
    }
}
