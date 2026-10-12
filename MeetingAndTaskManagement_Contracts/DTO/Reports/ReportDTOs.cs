namespace MeetingAndTaskManagement_Contracts.DTO.Reports
{
    // Tham số chung của các báo cáo: khoảng ngày theo giờ Việt Nam, gồm cả hai đầu (BR-GEN-01); tối đa 366 ngày (BR-RPT-03)
    public static class ReportLimits
    {
        public const int MaxDays = 366;
    }

    public static class TaskReportGroupBy
    {
        public const string Department = "department";
        public const string Project = "project";
        public const string User = "user";
    }

    // GET /reports/tasks (FR-RPT-02)
    public class TaskReportQueryDTO
    {
        // department | project | user
        public string GroupBy { get; set; } = TaskReportGroupBy.Department;
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public int? DepartmentId { get; set; }
        public int? ProjectId { get; set; }
    }

    // GET /reports/meetings (FR-RPT-03)
    public class MeetingReportQueryDTO
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public int? DepartmentId { get; set; }
    }

    // GET /reports/rooms (FR-RPT-05)
    public class RoomReportQueryDTO
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public int? RoomId { get; set; }
    }

    // BR-RPT-01: một dòng của báo cáo công việc
    public class TaskReportRowDTO
    {
        // Id của phòng ban, dự án hoặc người dùng; null cho nhóm "chưa có phòng ban" hoặc "không thuộc dự án"
        public int? Key { get; set; }
        public string Name { get; set; } = string.Empty;
        public int Total { get; set; }
        public int Done { get; set; }
        // Cần làm, Đang làm, Chờ duyệt
        public int Open { get; set; }
        public int NoDueDate { get; set; }
        // Chỉ tính công việc có hạn chót
        public int OnTime { get; set; }
        public int Late { get; set; }
        public int Overdue { get; set; }
        // Hoàn thành ÷ Tổng, từ 0 đến 1
        public double CompletionRate { get; set; }
    }

    public class TaskReportDTO
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public string GroupBy { get; set; } = TaskReportGroupBy.Department;
        public List<TaskReportRowDTO> Rows { get; set; } = new();
        public TaskReportRowDTO Totals { get; set; } = new();
    }

    // BR-RPT-02: một dòng của báo cáo cuộc họp theo phòng ban
    public class MeetingReportRowDTO
    {
        public int DepartmentId { get; set; }
        public string DepartmentName { get; set; } = string.Empty;
        // Số cuộc họp do người thuộc phòng ban tổ chức, và tổng thời lượng theo lịch của chúng (giờ)
        public int MeetingCount { get; set; }
        public double ScheduledHours { get; set; }
        // Σ (thời lượng × số nhân viên của phòng ban có điểm danh Present) trên các cuộc họp Đã kết thúc (giờ)
        public double EmployeeHours { get; set; }
        // Số lượt có mặt và số lượt đã điểm danh của nhân viên phòng ban, trên các cuộc họp Đã kết thúc
        public int PresentCount { get; set; }
        public int MarkedCount { get; set; }
        // PresentCount ÷ MarkedCount, từ 0 đến 1; null khi chưa có lượt điểm danh nào
        public double? AttendanceRate { get; set; }
    }

    public class MeetingReportDTO
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public List<MeetingReportRowDTO> Rows { get; set; } = new();
    }

    // BR-RPT-02: một dòng của báo cáo sử dụng phòng
    public class RoomReportRowDTO
    {
        public int RoomId { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public int MeetingCount { get; set; }
        // Σ thời lượng họp của phòng (giờ)
        public double UsedHours { get; set; }
        // Giờ làm việc mỗi ngày × số ngày làm việc trong khoảng (giờ)
        public double AvailableHours { get; set; }
        // UsedHours ÷ AvailableHours, có thể vượt 1 khi họp ngoài giờ làm việc
        public double UtilizationRate { get; set; }
    }

    public class RoomReportDTO
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public double WorkdayHours { get; set; }
        public int WorkingDays { get; set; }
        public List<RoomReportRowDTO> Rows { get; set; } = new();
    }
}
