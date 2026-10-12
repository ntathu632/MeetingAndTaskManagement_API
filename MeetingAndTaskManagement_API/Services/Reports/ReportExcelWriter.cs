using ClosedXML.Excel;
using MeetingAndTaskManagement_Contracts.DTO.Reports;

namespace MeetingAndTaskManagement_API.Services.Reports
{
    // FR-RPT-04: xuất báo cáo ra Excel; số liệu lấy từ cùng DTO với màn hình nên khớp nhau
    public static class ReportExcelWriter
    {
        public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        // Bảng màu theo giao diện MeetSpace
        private static readonly XLColor Primary = XLColor.FromHtml("#4A719E");
        private static readonly XLColor Brown = XLColor.FromHtml("#79573F");
        private static readonly XLColor Beige = XLColor.FromHtml("#EDE2D3");
        private static readonly XLColor Band = XLColor.FromHtml("#F8F4EE");
        private static readonly XLColor Line = XLColor.FromHtml("#D9CFC1");
        private static readonly XLColor Muted = XLColor.FromHtml("#6B7280");
        private static readonly XLColor Good = XLColor.FromHtml("#2E7D32");
        private static readonly XLColor Bad = XLColor.FromHtml("#C0392B");

        private const int HeaderRow = 4;
        private const int FirstDataRow = 5;

        private enum Kind { Text, Count, Hours, Percent }

        public static byte[] WriteTaskReport(TaskReportDTO report)
        {
            var groupTitle = report.GroupBy switch
            {
                TaskReportGroupBy.Project => "Dự án",
                TaskReportGroupBy.User => "Người dùng",
                _ => "Phòng ban"
            };
            string[] headers = ["Công việc theo " + groupTitle.ToLowerInvariant(), "Tổng", "Hoàn thành", "Đang mở", "Không hạn chót", "Đúng hạn", "Trễ hạn", "Quá hạn", "Tỷ lệ hoàn thành"];
            Kind[] kinds = [Kind.Text, Kind.Count, Kind.Count, Kind.Count, Kind.Count, Kind.Count, Kind.Count, Kind.Count, Kind.Percent];

            return Build("Báo cáo công việc", report.From, report.To, headers, kinds,
                sheet =>
                {
                    var row = FirstDataRow;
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
                        row++;
                    }
                    return row - 1;
                },
                (sheet, lastRow) =>
                {
                    // Trễ hạn, quá hạn lớn hơn 0 thì tô đỏ; tỷ lệ hoàn thành từ 80% tô xanh, dưới 50% tô đỏ
                    HighlightPositive(sheet, 7, lastRow - 1);
                    HighlightPositive(sheet, 8, lastRow - 1);
                    HighlightRate(sheet, 9, lastRow - 1);
                },
                hasTotalRow: true);
        }

        public static byte[] WriteMeetingReport(MeetingReportDTO report)
        {
            string[] headers = ["Phòng ban", "Số cuộc họp", "Giờ họp theo lịch", "Giờ họp của nhân viên", "Lượt có mặt", "Lượt điểm danh", "Tỷ lệ có mặt"];
            Kind[] kinds = [Kind.Text, Kind.Count, Kind.Hours, Kind.Hours, Kind.Count, Kind.Count, Kind.Percent];

            return Build("Báo cáo cuộc họp", report.From, report.To, headers, kinds,
                sheet =>
                {
                    var row = FirstDataRow;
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
                        }
                        else
                        {
                            var cell = sheet.Cell(row, 7);
                            cell.Value = "Chưa điểm danh";
                            cell.Style.Font.Italic = true;
                            cell.Style.Font.FontColor = Muted;
                        }
                        row++;
                    }
                    return row - 1;
                },
                (sheet, lastRow) => HighlightRate(sheet, 7, lastRow));
        }

        public static byte[] WriteRoomReport(RoomReportDTO report)
        {
            string[] headers = ["Phòng họp", "Số lượt sử dụng", "Giờ đã dùng", "Giờ khả dụng", "Tỷ lệ sử dụng"];
            Kind[] kinds = [Kind.Text, Kind.Count, Kind.Hours, Kind.Hours, Kind.Percent];

            return Build("Báo cáo sử dụng phòng", report.From, report.To, headers, kinds,
                sheet =>
                {
                    var row = FirstDataRow;
                    foreach (var item in report.Rows)
                    {
                        sheet.Cell(row, 1).Value = item.RoomName;
                        sheet.Cell(row, 2).Value = item.MeetingCount;
                        sheet.Cell(row, 3).Value = item.UsedHours;
                        sheet.Cell(row, 4).Value = item.AvailableHours;
                        sheet.Cell(row, 5).Value = item.UtilizationRate;
                        row++;
                    }
                    return row - 1;
                },
                note: $"Giờ làm việc mỗi ngày: {report.WorkdayHours}; số ngày làm việc trong khoảng: {report.WorkingDays}");
        }

        private static byte[] Build(string title, DateOnly from, DateOnly to, string[] headers, Kind[] kinds,
            Func<IXLWorksheet, int> fill, Action<IXLWorksheet, int>? decorate = null, bool hasTotalRow = false, string? note = null)
        {
            using var workbook = new XLWorkbook();
            workbook.Style.Font.FontName = "Calibri";
            workbook.Style.Font.FontSize = 11;
            var sheet = workbook.Worksheets.Add(title);
            sheet.TabColor = Primary;
            sheet.ShowGridLines = false;
            var lastCol = headers.Length;

            // Tiêu đề, khoảng ngày, thời điểm xuất (giờ Việt Nam, BR-GEN-01)
            var titleCell = sheet.Range(1, 1, 1, lastCol).Merge();
            titleCell.Value = title;
            titleCell.Style.Font.Bold = true;
            titleCell.Style.Font.FontSize = 18;
            titleCell.Style.Font.FontColor = Brown;
            titleCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Row(1).Height = 32;

            var rangeCell = sheet.Range(2, 1, 2, lastCol).Merge();
            rangeCell.Value = $"Từ {from:dd/MM/yyyy} đến {to:dd/MM/yyyy}";
            rangeCell.Style.Font.FontSize = 12;
            rangeCell.Style.Font.FontColor = Primary;
            rangeCell.Style.Font.Bold = true;

            var exportedCell = sheet.Range(3, 1, 3, lastCol).Merge();
            exportedCell.Value = $"Xuất lúc {DateTime.UtcNow.AddHours(7):HH:mm dd/MM/yyyy} (giờ Việt Nam)";
            exportedCell.Style.Font.FontSize = 10;
            exportedCell.Style.Font.Italic = true;
            exportedCell.Style.Font.FontColor = Muted;

            // Hàng tiêu đề cột
            for (var i = 0; i < lastCol; i++)
            {
                sheet.Cell(HeaderRow, i + 1).Value = headers[i];
            }
            var headerRange = sheet.Range(HeaderRow, 1, HeaderRow, lastCol);
            headerRange.Style.Font.Bold = true;
            headerRange.Style.Font.FontColor = XLColor.White;
            headerRange.Style.Fill.BackgroundColor = Primary;
            headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            headerRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            headerRange.Style.Alignment.WrapText = true;
            sheet.Row(HeaderRow).Height = 34;
            sheet.Cell(HeaderRow, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            var lastRow = fill(sheet);

            // Dữ liệu: định dạng theo loại cột, viền mảnh, dòng xen màu
            for (var col = 1; col <= lastCol; col++)
            {
                var column = sheet.Range(FirstDataRow, col, Math.Max(lastRow, FirstDataRow), col);
                switch (kinds[col - 1])
                {
                    case Kind.Count:
                        column.Style.NumberFormat.Format = "#,##0";
                        column.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        break;
                    case Kind.Hours:
                        column.Style.NumberFormat.Format = "#,##0.0";
                        column.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        break;
                    case Kind.Percent:
                        column.Style.NumberFormat.Format = "0.0%";
                        column.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        break;
                    default:
                        column.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                        column.Style.Alignment.Indent = 1;
                        break;
                }
            }

            if (lastRow >= FirstDataRow)
            {
                for (var row = FirstDataRow; row <= lastRow; row++)
                {
                    sheet.Row(row).Height = 22;
                    if ((row - FirstDataRow) % 2 == 1)
                    {
                        sheet.Range(row, 1, row, lastCol).Style.Fill.BackgroundColor = Band;
                    }
                }

                if (hasTotalRow)
                {
                    var total = sheet.Range(lastRow, 1, lastRow, lastCol);
                    total.Style.Font.Bold = true;
                    total.Style.Fill.BackgroundColor = Beige;
                    total.Style.Border.TopBorder = XLBorderStyleValues.Medium;
                    total.Style.Border.TopBorderColor = Brown;
                }

                decorate?.Invoke(sheet, lastRow);
            }

            var table = sheet.Range(HeaderRow, 1, Math.Max(lastRow, HeaderRow), lastCol);
            table.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            table.Style.Border.OutsideBorderColor = Line;
            table.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            table.Style.Border.InsideBorderColor = Line;
            table.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            if (note != null)
            {
                var noteCell = sheet.Range(lastRow + 2, 1, lastRow + 2, lastCol).Merge();
                noteCell.Value = note;
                noteCell.Style.Font.Italic = true;
                noteCell.Style.Font.FontColor = Muted;
                noteCell.Style.Alignment.WrapText = true;
                noteCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                sheet.Row(lastRow + 2).Height = 32;
            }

            // Độ rộng cột: cột đầu theo nội dung, các cột số đủ rộng cho tiêu đề xuống dòng
            sheet.Column(1).AdjustToContents(FirstDataRow, Math.Max(lastRow, FirstDataRow));
            sheet.Column(1).Width = Math.Clamp(sheet.Column(1).Width + 4, 28, 52);
            for (var col = 2; col <= lastCol; col++)
            {
                sheet.Column(col).Width = 16;
            }

            // Cố định hàng tiêu đề khi cuộn; in ngang vừa một trang rộng, lặp hàng tiêu đề
            sheet.SheetView.FreezeRows(HeaderRow);
            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
            sheet.PageSetup.FitToPages(1, 0);
            sheet.PageSetup.SetRowsToRepeatAtTop(HeaderRow, HeaderRow);
            sheet.PageSetup.Margins.Left = 0.5;
            sheet.PageSetup.Margins.Right = 0.5;

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        // Giá trị lớn hơn 0 thì chữ đỏ đậm (trễ hạn, quá hạn)
        private static void HighlightPositive(IXLWorksheet sheet, int column, int lastRow)
        {
            if (lastRow < FirstDataRow) return;
            var format = sheet.Range(FirstDataRow, column, lastRow, column).AddConditionalFormat();
            format.WhenGreaterThan(0).Font.SetFontColor(Bad).Font.SetBold();
        }

        // Tỷ lệ từ 80% trở lên chữ xanh đậm, dưới 50% chữ đỏ đậm
        private static void HighlightRate(IXLWorksheet sheet, int column, int lastRow)
        {
            if (lastRow < FirstDataRow) return;
            // Dùng công thức có ISNUMBER vì chữ "Chưa điểm danh" so sánh lớn hơn mọi số trong Excel
            var range = sheet.Range(FirstDataRow, column, lastRow, column);
            var cell = $"{XLHelper.GetColumnLetterFromNumber(column)}{FirstDataRow}";
            range.AddConditionalFormat().WhenIsTrue($"=AND(ISNUMBER({cell}),{cell}>=0.8)").Font.SetFontColor(Good).Font.SetBold();
            range.AddConditionalFormat().WhenIsTrue($"=AND(ISNUMBER({cell}),{cell}<0.5)").Font.SetFontColor(Bad).Font.SetBold();
        }
    }
}
