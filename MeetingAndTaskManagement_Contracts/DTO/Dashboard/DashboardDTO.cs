using MeetingAndTaskManagement_Contracts.Enums;

namespace MeetingAndTaskManagement_Contracts.DTO.Dashboard
{
    // GET /dashboard/me (FR-RPT-01, BR-RPT-04): số liệu cá nhân của người đăng nhập
    public class DashboardDTO
    {
        // Số thẻ tối đa mỗi danh sách; vượt thì chỉ trả phần đầu kèm tổng số
        public const int MaxItems = 10;

        // "Hôm nay" theo giờ Việt Nam (BR-GEN-01)
        public DateOnly Today { get; set; }
        // Cuộc họp hôm nay mà người dùng tham dự với phản hồi khác Từ chối
        public List<DashboardMeetingDTO> TodayMeetings { get; set; } = new();
        // Công việc được giao, chưa xong, hạn chót là hôm nay hoặc ngày mai
        public DashboardTaskListDTO DueSoon { get; set; } = new();
        // Công việc được giao đang quá hạn (BR-TSK-05)
        public DashboardTaskListDTO Overdue { get; set; } = new();
        // Công việc được giao theo trạng thái, trừ Đã hủy; đủ 4 trạng thái kể cả khi bằng 0
        public List<DashboardStatusCountDTO> TasksByStatus { get; set; } = new();
    }

    public class DashboardMeetingDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public MeetingType Type { get; set; }
        public string? RoomName { get; set; }
        public MeetingStatus Status { get; set; }
        // Phản hồi của chính người dùng
        public ParticipantResponse MyResponse { get; set; }
    }

    public class DashboardTaskListDTO
    {
        public int TotalItems { get; set; }
        public List<DashboardTaskDTO> Items { get; set; } = new();
    }

    public class DashboardTaskDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? ProjectName { get; set; }
        public DateOnly? DueDate { get; set; }
        public TaskPriority Priority { get; set; }
        public WorkTaskStatus Status { get; set; }
        public int Progress { get; set; }
    }

    public class DashboardStatusCountDTO
    {
        public WorkTaskStatus Status { get; set; }
        public int Count { get; set; }
    }
}
