using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    // GET /projects (FR-PRJ-05). SRS 8.1: page mặc định 1, pageSize mặc định 20, tối đa 100
    public class ProjectQueryDTO
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public ProjectStatus? Status { get; set; }
        // Mặc định ẩn dự án đã lưu trữ (BR-PRJ-05)
        public bool Archived { get; set; }
        public string? Keyword { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = DefaultPageSize;
        // name | startDate | endDate
        public string SortBy { get; set; } = "name";
        // asc | desc
        public string SortDir { get; set; } = "asc";
    }
}
