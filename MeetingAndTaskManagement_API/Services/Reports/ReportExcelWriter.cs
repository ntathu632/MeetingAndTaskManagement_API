using ClosedXML.Excel;
using MeetingAndTaskManagement_Contracts.DTO.Reports;

namespace MeetingAndTaskManagement_API.Services.Reports
{
    // FR-RPT-04: xuất báo cáo ra Excel; số liệu lấy từ cùng DTO với màn hình nên khớp nhau
    public static class ReportExcelWriter
    {
        public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        public static byte[] WriteTaskReport(TaskReportDTO report)
        {
            var groupTitle = report.GroupBy switch
            {
                TaskReportGroupBy.Project => "Dự án",
                TaskReportGroupBy.User => "Người dùng",
                _ => "Phòng ban"
            };
            string[] headers = ["Công việc theo " + groupTitle.ToLowerInvariant(), "Tổng", "Hoàn thành", "Đang mở", "Không hạn chót", "Đúng hạn", "Trễ hạn", "Quá hạn", "Tỷ lệ hoàn thành"];

            return Build("Báo cáo công việc", report.From, report.To, headers, sheet =>
            {
                var row = 5;
                foreach (var item in report.Rows.Append(report.Totals))
                {
                    var isTotal = ReferenceEquals(item, report.Totals);
                    sheet.Cell(row, 1).Value = isTotal ? "Tổng cộng" : item.Name;
                    sheet.Cell(row, 2).Value = item.Total;
                    sheet.Cell(row, 3).Value = item.Done;
                    sheet.Cell(row, 4).Value = item.Open;
                    sheet.Cell(row, 5).Value = item.NoDueDate;
                    sheet.Cell(row, 6).Value = item.OnTime;
                    sheet.Cell(row, 7).Value = item.Late;
                    sheet.Cell(row, 8).Value = item.Overdue;
                    sheet.Cell(row, 9).Value = item.CompletionRate;
                    sheet.Cell(row, 9).Style.NumberFormat.Format = "0.0%";
                    if (isTotal)
                    {
                        sheet.Row(row).Style.Font.Bold = true;
                    }
                    row++;
                }
            });
        }

        public static byte[] WriteMeetingReport(MeetingReportDTO report)
        {
            string[] headers = ["Phòng ban", "Số cuộc họp", "Giờ họp theo lịch", "Giờ họp của nhân viên", "Lượt có mặt", "Lượt điểm danh", "Tỷ lệ có mặt"];

            return Build("Báo cáo cuộc họp", report.From, report.To, headers, sheet =>
            {
                var row = 5;
                foreach (var item in report.Rows)
                {
                    sheet.Cell(row, 1).Value = item.DepartmentName;
                    sheet.Cell(row, 2).Value = item.MeetingCount;
                    sheet.Cell(row, 3).Value = item.ScheduledHours;
                    sheet.Cell(row, 4).Value = item.EmployeeHours;
                    sheet.Cell(row, 5).Value = item.PresentCount;
                    sheet.Cell(row, 6).Value = item.MarkedCount;
                    if (item.AttendanceRate != null)
                    {
                        sheet.Cell(row, 7).Value = item.AttendanceRate.Value;
                        sheet.Cell(row, 7).Style.NumberFormat.Format = "0.0%";
                    }
                    else
                    {
                        sheet.Cell(row, 7).Value = "Chưa điểm danh";
                    }
                    row++;
                }
            });
        }

        public static byte[] WriteRoomReport(RoomReportDTO report)
        {
            string[] headers = ["Phòng họp", "Số cuộc họp", "Giờ đã dùng", "Giờ khả dụng", "Tỷ lệ sử dụng"];

            return Build("Báo cáo sử dụng phòng", report.From, report.To, headers, sheet =>
            {
                var row = 5;
                foreach (var item in report.Rows)
                {
                    sheet.Cell(row, 1).Value = item.RoomName;
                    sheet.Cell(row, 2).Value = item.MeetingCount;
                    sheet.Cell(row, 3).Value = item.UsedHours;
                    sheet.Cell(row, 4).Value = item.AvailableHours;
                    sheet.Cell(row, 5).Value = item.UtilizationRate;
                    sheet.Cell(row, 5).Style.NumberFormat.Format = "0.0%";
                    row++;
                }
                sheet.Cell(row + 1, 1).Value = $"Giờ làm việc mỗi ngày: {report.WorkdayHours}; số ngày làm việc trong khoảng: {report.WorkingDays}";
            });
        }

        private static byte[] Build(string title, DateOnly from, DateOnly to, string[] headers, Action<IXLWorksheet> fill)
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add(title);
            sheet.Cell(1, 1).Value = title;
            sheet.Cell(1, 1).Style.Font.Bold = true;
            sheet.Cell(1, 1).Style.Font.FontSize = 14;
            sheet.Cell(2, 1).Value = $"Từ {from:dd/MM/yyyy} đến {to:dd/MM/yyyy}";
            for (var i = 0; i < headers.Length; i++)
            {
                var cell = sheet.Cell(4, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.LightGray;
            }
            fill(sheet);
            sheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }
    }
}
