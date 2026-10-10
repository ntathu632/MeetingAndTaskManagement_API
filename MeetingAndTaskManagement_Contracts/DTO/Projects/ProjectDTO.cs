using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Projects
{
    public class ProjectMemberDTO
    {
        public int UserId { get; set; }
        // Người đã vô hiệu kèm "(đã vô hiệu)", người đã ẩn danh hóa hiển thị "Người dùng đã xóa" (BR-GEN-03)
        public string FullName { get; set; } = string.Empty;
        public ProjectRole ProjectRole { get; set; }
        public DateTime JoinedAt { get; set; }
    }

    // GET /projects/{id} (FR-PRJ-05)
    public class ProjectDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public ProjectStatus Status { get; set; }
        public bool IsArchived { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public int OwnerId { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        // Người xem là trưởng dự án hoặc Admin, để giao diện ẩn/hiện nút (SRS 9.1)
        public bool CanManage { get; set; }
        public List<ProjectMemberDTO> Members { get; set; } = new();
    }

    // Một dòng của GET /projects
    public class ProjectListItemDTO
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateOnly? StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public ProjectStatus Status { get; set; }
        public bool IsArchived { get; set; }
        public int MemberCount { get; set; }
    }
}
