using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Availability
{
    // GET /availability (FR-MTG-17, BR-MTG-18): khoảng UTC (hậu tố Z), tối đa 20 người và 14 ngày
    public class AvailabilityQueryDTO
    {
        public const int MaxUsers = 20;
        public const int MaxDays = 14;

        // Danh sách id cách nhau bởi dấu phẩy, ví dụ 1,2,3
        public string? UserIds { get; set; }
        public DateTimeOffset? From { get; set; }
        public DateTimeOffset? To { get; set; }
    }

    public class AvailabilitySlotDTO
    {
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public AvailabilityStatus Status { get; set; }
    }

    // Không trả tiêu đề hay địa điểm
    public class UserAvailabilityDTO
    {
        public int UserId { get; set; }
        public List<AvailabilitySlotDTO> Slots { get; set; } = new();
    }
}
