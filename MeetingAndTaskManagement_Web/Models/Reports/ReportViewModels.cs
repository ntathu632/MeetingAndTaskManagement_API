using MeetingAndTaskManagement_Contracts.DTO.Reports;

namespace MeetingAndTaskManagement_Web.Models.Reports
{
    // Bộ lọc khoảng ngày chung của các báo cáo (BR-RPT-03); bỏ trống thì dùng tháng hiện tại theo giờ Việt Nam
    public class ReportRangeViewModel
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
    }

    public class TaskReportViewModel
    {
        public string GroupBy { get; set; } = TaskReportGroupBy.Department;
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public TaskReportDTO Report { get; set; } = new();
    }

    public class MeetingReportViewModel
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public MeetingReportDTO Report { get; set; } = new();
    }

    public class RoomReportViewModel
    {
        public DateOnly From { get; set; }
        public DateOnly To { get; set; }
        public RoomReportDTO Report { get; set; } = new();
    }

    public static class ReportLabels
    {
        public static string GroupBy(string groupBy) => groupBy switch
        {
            TaskReportGroupBy.Project => "Dự án",
            TaskReportGroupBy.User => "Người được giao",
            _ => "Phòng ban"
        };

        // Từ 0 đến 1 thành "12,5%"
        public static string Percent(double rate) => (rate * 100).ToString("0.#") + "%";

        public static string Hours(double hours) => hours.ToString("0.##") + " giờ";

        // Độ rộng thanh biểu đồ, giới hạn 0–100
        public static int BarWidth(double rate) => (int)Math.Round(Math.Clamp(rate, 0, 1) * 100);
    }
}
