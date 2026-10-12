namespace MeetingAndTaskManagement_Contracts.DTO.System
{
    // GET /admin/activity-logs (FR-SYS-01). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class ActivityLogQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public int? UserId { get; set; }
        // Tìm theo họ tên hoặc email của người thực hiện (chứa chuỗi, tối đa 100 ký tự)
        public string? Search { get; set; }
        // Chỉ người thực hiện thuộc đúng phòng ban này (không gồm phòng ban con); 0 = người không thuộc phòng ban nào (Quản trị viên)
        public int? DepartmentId { get; set; }
        public string? Action { get; set; }
        // true: chỉ các thao tác Admin ngoài vai trò; false: chỉ các thao tác còn lại; bỏ trống: tất cả
        public bool? AdminOverride { get; set; }
        // Ngày theo giờ Việt Nam (BR-GEN-01), gồm cả ngày From và ngày To
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
    }
}
