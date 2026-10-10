using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Projects
{
    // Nhãn tiếng Việt và màu huy hiệu (Bootstrap 5.1: không dùng text-bg-*, dùng bg-* kèm text-dark khi cần)
    public static class ProjectLabels
    {
        public static string Status(ProjectStatus status) => status switch
        {
            ProjectStatus.Planning => "Chưa bắt đầu",
            ProjectStatus.Active => "Đang thực hiện",
            ProjectStatus.OnHold => "Tạm dừng",
            ProjectStatus.Completed => "Hoàn thành",
            ProjectStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };

        public static string StatusBadge(ProjectStatus status) => status switch
        {
            ProjectStatus.Planning => "bg-secondary",
            ProjectStatus.Active => "bg-primary",
            ProjectStatus.OnHold => "bg-warning text-dark",
            ProjectStatus.Completed => "bg-success",
            ProjectStatus.Cancelled => "bg-danger",
            _ => "bg-secondary"
        };

        public static string Role(ProjectRole role) => role switch
        {
            ProjectRole.Lead => "Trưởng dự án",
            ProjectRole.Member => "Thành viên",
            _ => role.ToString()
        };

        public static string Date(DateOnly? date) => date?.ToString("dd/MM/yyyy") ?? "—";
    }
}
