using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Web.Models.Tasks
{
    // Nhãn tiếng Việt và màu huy hiệu (Bootstrap 5.1: không dùng text-bg-*, dùng bg-* kèm text-dark khi cần).
    // Màu ưu tiên theo SRS 9.1: Khẩn cấp đỏ, Cao cam, Trung bình xanh dương, Thấp xám
    public static class TaskLabels
    {
        public static string Status(WorkTaskStatus status) => status switch
        {
            WorkTaskStatus.Todo => "Cần làm",
            WorkTaskStatus.InProgress => "Đang làm",
            WorkTaskStatus.Review => "Chờ duyệt",
            WorkTaskStatus.Done => "Hoàn thành",
            WorkTaskStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };

        public static string StatusBadge(WorkTaskStatus status) => status switch
        {
            WorkTaskStatus.Todo => "bg-secondary",
            WorkTaskStatus.InProgress => "bg-primary",
            WorkTaskStatus.Review => "bg-warning text-dark",
            WorkTaskStatus.Done => "bg-success",
            WorkTaskStatus.Cancelled => "bg-dark",
            _ => "bg-secondary"
        };

        public static string Priority(TaskPriority priority) => priority switch
        {
            TaskPriority.Low => "Thấp",
            TaskPriority.Medium => "Trung bình",
            TaskPriority.High => "Cao",
            TaskPriority.Urgent => "Khẩn cấp",
            _ => priority.ToString()
        };

        public static string PriorityBadge(TaskPriority priority) => priority switch
        {
            TaskPriority.Urgent => "bg-danger",
            TaskPriority.High => "bg-warning text-dark",
            TaskPriority.Medium => "bg-info text-dark",
            _ => "bg-light text-dark border"
        };

        public static string Scope(TaskListScope scope) => scope switch
        {
            TaskListScope.Mine => "Việc của tôi",
            TaskListScope.Assigned => "Tôi giao",
            TaskListScope.Project => "Theo dự án",
            TaskListScope.Meeting => "Theo cuộc họp",
            TaskListScope.Watching => "Tôi theo dõi",
            _ => scope.ToString()
        };

        public static string Date(DateOnly? date) => date?.ToString("dd/MM/yyyy") ?? "—";

        public static string HistoryField(TaskHistoryField field) => field switch
        {
            TaskHistoryField.Title => "Tiêu đề",
            TaskHistoryField.Description => "Mô tả",
            TaskHistoryField.ProjectId => "Dự án",
            TaskHistoryField.AssigneeId => "Người được giao",
            TaskHistoryField.StartDate => "Ngày bắt đầu",
            TaskHistoryField.DueDate => "Hạn chót",
            TaskHistoryField.Priority => "Độ ưu tiên",
            TaskHistoryField.Status => "Trạng thái",
            TaskHistoryField.Progress => "Tiến độ",
            TaskHistoryField.RequireApproval => "Yêu cầu duyệt",
            TaskHistoryField.Labels => "Nhãn",
            _ => field.ToString()
        };

        // Giá trị cũ hoặc mới của một dòng lịch sử, đổi sang chữ người dùng đọc được; name là tên người hoặc dự án do API trả kèm
        public static string HistoryValue(TaskHistoryField field, string? value, string? name)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "(trống)";
            }

            return field switch
            {
                TaskHistoryField.AssigneeId or TaskHistoryField.ProjectId => name ?? "(không rõ)",
                TaskHistoryField.Status when Enum.TryParse<WorkTaskStatus>(value, out var status) => Status(status),
                TaskHistoryField.Priority when Enum.TryParse<TaskPriority>(value, out var priority) => Priority(priority),
                TaskHistoryField.StartDate or TaskHistoryField.DueDate when DateOnly.TryParseExact(value, "yyyy-MM-dd", out var date) => Date(date),
                TaskHistoryField.Progress => $"{value}%",
                TaskHistoryField.RequireApproval => value == bool.TrueString ? "Có" : "Không",
                _ => value
            };
        }
    }
}
