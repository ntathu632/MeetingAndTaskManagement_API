using System.Text.RegularExpressions;
using ClosedXML.Excel;
using MeetingAndTaskManagement_Contracts.DTO.Users;

namespace MeetingAndTaskManagement_API.Services.Users
{
    // Xuất danh sách người dùng ra Excel: sheet "Tất cả" rồi mỗi phòng ban một sheet (kể cả phòng chưa có người)
    public static class UserExcelWriter
    {
        public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        // Bảng màu theo giao diện MeetSpace (cùng bảng với ReportExcelWriter)
        private static readonly XLColor Primary = XLColor.FromHtml("#4A719E");
        private static readonly XLColor Brown = XLColor.FromHtml("#79573F");
        private static readonly XLColor Band = XLColor.FromHtml("#F8F4EE");
        private static readonly XLColor Line = XLColor.FromHtml("#D9CFC1");
        private static readonly XLColor Muted = XLColor.FromHtml("#6B7280");
        private static readonly XLColor Bad = XLColor.FromHtml("#C0392B");

        private const int HeaderRow = 4;
        private const int FirstDataRow = 5;

        public record DepartmentInfo(int Id, string Name);

        // onlyDepartmentId: đang lọc theo một phòng ban thì chỉ xuất sheet của phòng ban đó
        public static byte[] Write(IReadOnlyList<UserDTO> users, IReadOnlyList<DepartmentInfo> departments, int? onlyDepartmentId, DateTime exportedAtUtc)
        {
            using var workbook = new XLWorkbook();
            workbook.Style.Font.FontName = "Calibri";
            workbook.Style.Font.FontSize = 11;
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var exportedAt = exportedAtUtc.AddHours(7);

            if (onlyDepartmentId == null)
            {
                AddSheet(workbook, usedNames, "Tất cả", "Danh sách người dùng · Tất cả", users, true, exportedAt);
            }

            foreach (var department in departments.Where(d => onlyDepartmentId == null || d.Id == onlyDepartmentId))
            {
                var members = users.Where(u => u.DepartmentId == department.Id).ToList();
                AddSheet(workbook, usedNames, department.Name, $"Danh sách người dùng · {department.Name}", members, false, exportedAt);
            }

            // Quản trị viên không thuộc phòng ban nào
            var withoutDepartment = users.Where(u => u.DepartmentId == null).ToList();
            if (onlyDepartmentId == null && withoutDepartment.Count > 0)
            {
                AddSheet(workbook, usedNames, "Không thuộc phòng ban", "Danh sách người dùng · Không thuộc phòng ban", withoutDepartment, false, exportedAt);
            }

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        private static void AddSheet(XLWorkbook workbook, HashSet<string> usedNames, string name, string title, IReadOnlyList<UserDTO> users, bool includeDepartment, DateTime exportedAt)
        {
            var sheet = workbook.Worksheets.Add(UniqueSheetName(name, usedNames));
            sheet.TabColor = Primary;
            sheet.ShowGridLines = false;

            string[] headers = includeDepartment
                ? ["STT", "Họ tên", "Email", "Số điện thoại", "Chức danh", "Phòng ban", "Vai trò", "Trạng thái", "Ngày tạo"]
                : ["STT", "Họ tên", "Email", "Số điện thoại", "Chức danh", "Vai trò", "Trạng thái", "Ngày tạo"];
            var lastCol = headers.Length;

            var titleCell = sheet.Range(1, 1, 1, lastCol).Merge();
            titleCell.Value = title;
            titleCell.Style.Font.Bold = true;
            titleCell.Style.Font.FontSize = 16;
            titleCell.Style.Font.FontColor = Brown;
            titleCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Row(1).Height = 30;

            var subtitle = sheet.Range(2, 1, 2, lastCol).Merge();
            subtitle.Value = $"{users.Count} người dùng · {users.Count(u => u.IsActive == true)} đang hoạt động";
            subtitle.Style.Font.Bold = true;
            subtitle.Style.Font.FontColor = Primary;

            var exported = sheet.Range(3, 1, 3, lastCol).Merge();
            exported.Value = $"Xuất lúc {exportedAt:HH:mm dd/MM/yyyy} (giờ Việt Nam)";
            exported.Style.Font.FontSize = 10;
            exported.Style.Font.Italic = true;
            exported.Style.Font.FontColor = Muted;

            for (var i = 0; i < lastCol; i++)
            {
                sheet.Cell(HeaderRow, i + 1).Value = headers[i];
            }
            var header = sheet.Range(HeaderRow, 1, HeaderRow, lastCol);
            header.Style.Font.Bold = true;
            header.Style.Font.FontColor = XLColor.White;
            header.Style.Fill.BackgroundColor = Primary;
            header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            header.Style.Alignment.WrapText = true;
            sheet.Row(HeaderRow).Height = 30;

            var row = FirstDataRow;
            var index = 1;
            foreach (var user in users)
            {
                var col = 1;
                sheet.Cell(row, col++).Value = index++;
                sheet.Cell(row, col++).Value = user.FullName;
                sheet.Cell(row, col++).Value = user.Email;
                var phone = sheet.Cell(row, col++);
                phone.Style.NumberFormat.Format = "@";
                phone.Value = user.PhoneNumber ?? string.Empty;
                sheet.Cell(row, col++).Value = user.Position ?? string.Empty;
                if (includeDepartment)
                {
                    sheet.Cell(row, col++).Value = user.DepartmentName ?? "—";
                }
                sheet.Cell(row, col++).Value = RoleName(user.Role);
                var status = sheet.Cell(row, col++);
                status.Value = user.IsActive == false ? "Đã vô hiệu" : "Đang hoạt động";
                if (user.IsActive == false)
                {
                    status.Style.Font.FontColor = Bad;
                    status.Style.Font.Bold = true;
                }
                var created = sheet.Cell(row, col);
                if (user.CreatedAt != null)
                {
                    created.Value = user.CreatedAt.Value.AddHours(7);
                    created.Style.DateFormat.Format = "dd/MM/yyyy";
                }
                sheet.Row(row).Height = 22;
                if ((row - FirstDataRow) % 2 == 1)
                {
                    sheet.Range(row, 1, row, lastCol).Style.Fill.BackgroundColor = Band;
                }
                row++;
            }

            var lastRow = row - 1;
            if (users.Count == 0)
            {
                var empty = sheet.Range(FirstDataRow, 1, FirstDataRow, lastCol).Merge();
                empty.Value = "Chưa có người dùng";
                empty.Style.Font.Italic = true;
                empty.Style.Font.FontColor = Muted;
                empty.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                sheet.Row(FirstDataRow).Height = 26;
                lastRow = FirstDataRow;
            }
            else
            {
                // Căn giữa cột STT, vai trò, trạng thái, ngày tạo; các cột chữ căn trái có lề
                CenterColumn(sheet, 1, lastRow);
                CenterColumn(sheet, lastCol - 2, lastRow);
                CenterColumn(sheet, lastCol - 1, lastRow);
                CenterColumn(sheet, lastCol, lastRow);
                for (var col = 2; col <= lastCol - 3; col++)
                {
                    var range = sheet.Range(FirstDataRow, col, lastRow, col);
                    range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    range.Style.Alignment.Indent = 1;
                }
                // Bộ lọc ngay trên hàng tiêu đề để Admin tự lọc, sắp xếp trong Excel
                sheet.Range(HeaderRow, 1, lastRow, lastCol).SetAutoFilter();
            }

            var table = sheet.Range(HeaderRow, 1, lastRow, lastCol);
            table.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            table.Style.Border.OutsideBorderColor = Line;
            table.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            table.Style.Border.InsideBorderColor = Line;
            table.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            sheet.Column(1).Width = 7;
            sheet.Column(2).Width = 28;
            sheet.Column(3).Width = 34;
            sheet.Column(4).Width = 16;
            sheet.Column(5).Width = 34;
            var next = 6;
            if (includeDepartment)
            {
                sheet.Column(next++).Width = 22;
            }
            sheet.Column(next++).Width = 16;
            sheet.Column(next++).Width = 16;
            sheet.Column(next).Width = 14;

            sheet.SheetView.FreezeRows(HeaderRow);
            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
            sheet.PageSetup.FitToPages(1, 0);
            sheet.PageSetup.SetRowsToRepeatAtTop(HeaderRow, HeaderRow);
        }

        private static void CenterColumn(IXLWorksheet sheet, int column, int lastRow)
        {
            sheet.Range(FirstDataRow, column, lastRow, column).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        private static string RoleName(string? role) => role switch
        {
            "Admin" => "Quản trị viên",
            "Manager" => "Quản lý",
            "Member" => "Nhân viên",
            _ => role ?? string.Empty
        };

        // Tên sheet tối đa 31 ký tự, không chứa [ ] : * ? / \ và không trùng nhau (không phân biệt hoa thường)
        private static string UniqueSheetName(string name, HashSet<string> used)
        {
            var clean = Regex.Replace(name, @"[\[\]:*?/\\]", " ").Trim();
            if (clean.Length == 0)
            {
                clean = "Sheet";
            }
            clean = clean.Length > 31 ? clean[..31].TrimEnd() : clean;

            var candidate = clean;
            var number = 2;
            while (!used.Add(candidate))
            {
                var suffix = $" ({number++})";
                candidate = (clean.Length + suffix.Length > 31 ? clean[..(31 - suffix.Length)].TrimEnd() : clean) + suffix;
            }
            return candidate;
        }
    }
}
