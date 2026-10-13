using System.Net;
using System.Text.RegularExpressions;
using MeetingAndTaskManagement_API.Exceptions;
using MeetingAndTaskManagement_API.Services.Meetings;
using MeetingAndTaskManagement_Contracts.Errors;
using MeetingAndTaskManagement_Contracts.DTO.Meetings;
using MeetingAndTaskManagement_Contracts.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MeetingAndTaskManagement_API.Services.Minutes
{
    public interface IMinutesPdfService
    {
        // FR-MIN-06: người xem được cuộc họp thì xuất được biên bản; trả về nội dung PDF và tên tệp gợi ý
        Task<(byte[] Content, string FileName)> GenerateAsync(int meetingId, int userId, bool isAdmin);
    }

    // FR-MIN-06: PDF gồm thông tin cuộc họp, người tham dự (phản hồi, điểm danh), agenda (đánh dấu mục đã thảo luận), ghi chú, kết luận, việc cần làm
    public class MinutesPdfService : IMinutesPdfService
    {
        // BR-GEN-01: hiển thị giờ Việt Nam (UTC+7)
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private readonly IMeetingService _meetingService;
        private readonly IMinutesService _minutesService;
        private readonly IMeetingTaskService _meetingTaskService;

        static MinutesPdfService()
        {
            // QuestPDF Community License (miễn phí cho dự án học tập, doanh thu dưới 1 triệu USD một năm); SRS mục 2.7
            QuestPDF.Settings.License = LicenseType.Community;
        }

        public MinutesPdfService(IMeetingService meetingService, IMinutesService minutesService, IMeetingTaskService meetingTaskService)
        {
            _meetingService = meetingService;
            _minutesService = minutesService;
            _meetingTaskService = meetingTaskService;
        }

        public async Task<(byte[] Content, string FileName)> GenerateAsync(int meetingId, int userId, bool isAdmin)
        {
            // Mỗi lệnh gọi tự kiểm tra quyền xem cuộc họp (không xem được → 404)
            var meeting = (await _meetingService.GetAsync(meetingId, userId, isAdmin)).Meeting;
            // Cuộc họp chưa bắt đầu thì chưa có biên bản để xuất
            if (meeting.Status is MeetingStatus.Draft or MeetingStatus.Scheduled)
            {
                throw new AppException(ErrorCodes.ValidationError, "Cuộc họp chưa bắt đầu nên chưa xuất được biên bản");
            }
            var minutes = (await _minutesService.GetAsync(meetingId, userId, isAdmin)).Minutes;
            var tasks = await _meetingTaskService.ListAsync(meetingId, userId, isAdmin);

            var blocks = ToBlocks(minutes.Content);
            var document = Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(style => style.FontSize(10.5f).FontColor(Ink).LineHeight(1.35f));

                page.Content().Column(column =>
                {
                    column.Spacing(14);
                    // Tiêu đề chỉ ở trang đầu
                    column.Item().Column(title =>
                    {
                        title.Item().AlignCenter().Text("BIÊN BẢN CUỘC HỌP").Bold().FontSize(20).FontColor(Navy);
                        title.Item().PaddingTop(2).AlignCenter().Text(meeting.Title).SemiBold().FontSize(13);
                        title.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor(Accent);
                    });
                    column.Item().Element(c => Info(c, meeting));
                    column.Item().Element(c => Participants(c, meeting));
                    column.Item().Element(c => Agenda(c, meeting.AgendaItems));
                    column.Item().Element(c => Discussion(c, blocks));
                    column.Item().Element(c => Conclusion(c, minutes.Conclusion));
                    column.Item().Element(c => Tasks(c, tasks));
                    column.Item().PaddingTop(10).Element(c => Signatures(c, meeting));
                });

                page.Footer().BorderTop(0.5f).BorderColor(Line).PaddingTop(4).Row(row =>
                {
                    row.RelativeItem().Text("MeetSpace · Biên bản cuộc họp").FontSize(8.5f).FontColor(Muted);
                    row.RelativeItem().AlignRight().Text(text =>
                    {
                        text.DefaultTextStyle(style => style.FontSize(8.5f).FontColor(Muted));
                        text.Span("Trang ");
                        text.CurrentPageNumber();
                        text.Span(" / ");
                        text.TotalPages();
                    });
                });
            }));

            return (document.GeneratePdf(), $"bien-ban-{meetingId}.pdf");
        }

        // Bảng màu và cỡ chữ dùng chung cho toàn bộ biên bản
        private const string Navy = "#35495B";
        private const string Accent = "#4A719E";
        private const string Soft = "#EEF2F7";
        private const string Line = "#D9DEE5";
        private const string Muted = "#6B7785";
        private const string Ink = "#1F2933";

        private static void SectionTitle(ColumnDescriptor column, string title)
        {
            column.Item().PaddingBottom(5).BorderLeft(3).BorderColor(Accent).PaddingLeft(7)
                .Text(title).Bold().FontSize(12).FontColor(Navy);
        }

        private static void Info(IContainer container, MeetingDTO meeting)
        {
            var rows = new List<(string Label, string Value)>
            {
                ("Thời gian", $"{Local(meeting.StartTime):dd/MM/yyyy HH:mm} – {Local(meeting.EndTime):HH:mm}"),
                ("Hình thức", (meeting.Type switch { MeetingType.Online => "Trực tuyến", MeetingType.Hybrid => "Kết hợp", _ => "Trực tiếp" }) + (meeting.RoomName != null ? " · " + meeting.RoomName : "")),
                ("Chủ trì", meeting.Chair.FullName),
                ("Thư ký", meeting.Secretary?.FullName ?? "—"),
                ("Người tổ chức", meeting.Organizer.FullName)
            };
            if (meeting.ProjectName != null) { rows.Add(("Dự án", meeting.ProjectName)); }
            if (meeting.StartedAt is { } started) { rows.Add(("Bắt đầu thực tế", $"{Local(started):dd/MM/yyyy HH:mm}")); }
            if (meeting.ClosedAt is { } closed) { rows.Add(("Kết thúc thực tế", $"{Local(closed):dd/MM/yyyy HH:mm}")); }
            rows.Add(("Trạng thái", StatusName(meeting.Status)));

            container.Column(column =>
            {
                SectionTitle(column, "I. THÔNG TIN CHUNG");
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(105); c.RelativeColumn(); });
                    foreach (var (label, value) in rows)
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor(Line).PaddingVertical(3).PaddingRight(6).Text(label).SemiBold().FontColor(Muted);
                        table.Cell().BorderBottom(0.5f).BorderColor(Line).PaddingVertical(3).Text(value);
                    }
                });
            });
        }

        private static void Participants(IContainer container, MeetingDTO meeting)
        {
            var participants = meeting.Participants;
            container.Column(column =>
            {
                SectionTitle(column, $"II. THÀNH PHẦN THAM DỰ ({participants.Count})");
                if (participants.Count == 0)
                {
                    column.Item().Text("Không có.").FontColor(Muted);
                    return;
                }
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(30); c.RelativeColumn(4); c.RelativeColumn(3); c.RelativeColumn(2); });
                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "STT", center: true);
                        HeaderCell(header.Cell(), "Họ và tên");
                        HeaderCell(header.Cell(), "Vai trò");
                        HeaderCell(header.Cell(), "Điểm danh");
                    });
                    var index = 0;
                    foreach (var item in participants)
                    {
                        index++;
                        var roles = new List<string>();
                        if (item.UserId == meeting.Organizer.Id) { roles.Add("Người tổ chức"); }
                        if (item.UserId == meeting.Chair.Id) { roles.Add("Chủ trì"); }
                        if (meeting.Secretary != null && item.UserId == meeting.Secretary.Id) { roles.Add("Thư ký"); }
                        BodyCell(table.Cell(), index.ToString(), center: true);
                        BodyCell(table.Cell(), item.FullName);
                        BodyCell(table.Cell(), string.Join(", ", roles));
                        BodyCell(table.Cell(), AttendanceName(item.Attendance));
                    }
                });
            });
        }

        private static void Agenda(IContainer container, List<MeetingAgendaItemDTO> items)
        {
            container.Column(column =>
            {
                SectionTitle(column, $"III. CHƯƠNG TRÌNH HỌP ({items.Count})");
                if (items.Count == 0)
                {
                    column.Item().Text("Không có.").FontColor(Muted);
                    return;
                }
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(30); c.RelativeColumn(5); c.RelativeColumn(3); c.RelativeColumn(2); });
                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "STT", center: true);
                        HeaderCell(header.Cell(), "Nội dung");
                        HeaderCell(header.Cell(), "Người trình bày");
                        HeaderCell(header.Cell(), "Thảo luận");
                    });
                    var index = 0;
                    foreach (var item in items.OrderBy(i => i.SortOrder))
                    {
                        index++;
                        BodyCell(table.Cell(), index.ToString(), center: true);
                        BodyCell(table.Cell(), item.Title);
                        BodyCell(table.Cell(), item.PresenterName ?? "—");
                        BodyCell(table.Cell(), item.IsDiscussed ? "Đã thảo luận" : "Chưa");
                    }
                });
            });
        }

        // Nội dung thảo luận: tiêu đề con in đậm, gạch đầu dòng thụt vào, đoạn văn xuống dòng gọn
        private static void Discussion(IContainer container, List<(string Kind, string Text)> blocks)
        {
            container.Column(column =>
            {
                SectionTitle(column, "IV. NỘI DUNG THẢO LUẬN");
                if (blocks.Count == 0)
                {
                    column.Item().Text("Chưa có nội dung.").FontColor(Muted);
                    return;
                }
                column.Item().Column(body =>
                {
                    body.Spacing(3);
                    foreach (var (kind, text) in blocks)
                    {
                        if (kind == "h")
                        {
                            body.Item().PaddingTop(4).Text(text).Bold().FontColor(Navy);
                        }
                        else if (kind == "li")
                        {
                            body.Item().Row(row =>
                            {
                                row.ConstantItem(14).PaddingLeft(4).Text("•").FontColor(Accent);
                                row.RelativeItem().Text(text);
                            });
                        }
                        else
                        {
                            body.Item().Text(text);
                        }
                    }
                });
            });
        }

        private static void Conclusion(IContainer container, string? conclusion)
        {
            container.Column(column =>
            {
                SectionTitle(column, "V. KẾT LUẬN");
                var has = !string.IsNullOrWhiteSpace(conclusion);
                column.Item().Background(Soft).Padding(8)
                    .Text(has ? conclusion! : "Chưa có kết luận.").FontColor(has ? Ink : Muted);
            });
        }

        private static void Tasks(IContainer container, List<MeetingTaskDTO> tasks)
        {
            container.Column(column =>
            {
                SectionTitle(column, $"VI. VIỆC CẦN LÀM SAU HỌP ({tasks.Count})");
                if (tasks.Count == 0)
                {
                    column.Item().Text("Không có.").FontColor(Muted);
                    return;
                }
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(30); c.RelativeColumn(5); c.RelativeColumn(3); c.RelativeColumn(2); c.RelativeColumn(2); });
                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "STT", center: true);
                        HeaderCell(header.Cell(), "Công việc");
                        HeaderCell(header.Cell(), "Người được giao");
                        HeaderCell(header.Cell(), "Hạn chót");
                        HeaderCell(header.Cell(), "Trạng thái");
                    });
                    var index = 0;
                    foreach (var task in tasks)
                    {
                        index++;
                        BodyCell(table.Cell(), index.ToString(), center: true);
                        BodyCell(table.Cell(), task.Title);
                        BodyCell(table.Cell(), task.AssigneeName);
                        BodyCell(table.Cell(), task.DueDate?.ToString("dd/MM/yyyy") ?? "—");
                        BodyCell(table.Cell(), TaskStatusName(task.Status));
                    }
                });
            });
        }

        // Khối chữ ký cuối biên bản: chủ trì và thư ký (không có thư ký thì chỉ chủ trì)
        private static void Signatures(IContainer container, MeetingDTO meeting)
        {
            container.ShowEntire().Row(row =>
            {
                void Block(IContainer c, string role, string name)
                {
                    c.Column(column =>
                    {
                        column.Item().AlignCenter().Text(role).Bold();
                        column.Item().AlignCenter().Text("(Ký, ghi rõ họ tên)").Italic().FontSize(9).FontColor(Muted);
                        column.Item().Height(55);
                        column.Item().AlignCenter().Text(name).Bold();
                    });
                }
                Block(row.RelativeItem(), "CHỦ TRÌ", meeting.Chair.FullName);
                if (meeting.Secretary != null) { Block(row.RelativeItem(), "THƯ KÝ", meeting.Secretary.FullName); }
            });
        }

        private static void HeaderCell(IContainer container, string text, bool center = false)
        {
            var cell = container.Background(Soft).BorderBottom(1).BorderColor(Accent).PaddingVertical(4).PaddingHorizontal(4);
            if (center) { cell.AlignCenter().Text(text).Bold().FontColor(Navy); }
            else { cell.Text(text).Bold().FontColor(Navy); }
        }

        private static void BodyCell(IContainer container, string text, bool center = false)
        {
            var cell = container.BorderBottom(0.5f).BorderColor(Line).PaddingVertical(4).PaddingHorizontal(4);
            if (center) { cell.AlignCenter().Text(text); }
            else { cell.Text(text); }
        }

        // Biên bản lưu HTML đã làm sạch (BR-MIN-04); tách thành khối: h (tiêu đề), li (gạch đầu dòng), p (đoạn văn)
        internal static List<(string Kind, string Text)> ToBlocks(string? html)
        {
            var result = new List<(string Kind, string Text)>();
            if (string.IsNullOrWhiteSpace(html)) { return result; }

            var normalized = Regex.Replace(html, @"<\s*br\s*/?>", "\n", RegexOptions.IgnoreCase);
            var pattern = new Regex(@"<\s*(h[1-6]|li|p|div)\b[^>]*>(.*?)<\s*/\s*\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var consumed = 0;
            foreach (Match match in pattern.Matches(normalized))
            {
                AddLoose(result, normalized.Substring(consumed, match.Index - consumed));
                var tag = match.Groups[1].Value.ToLowerInvariant();
                var text = Clean(match.Groups[2].Value);
                if (text.Length > 0)
                {
                    result.Add((tag.StartsWith("h") ? "h" : tag == "li" ? "li" : "p", text));
                }
                consumed = match.Index + match.Length;
            }
            AddLoose(result, normalized.Substring(consumed));
            return result;
        }

        private static void AddLoose(List<(string Kind, string Text)> result, string fragment)
        {
            var text = Clean(fragment);
            if (text.Length > 0) { result.Add(("p", text)); }
        }

        private static string Clean(string fragment)
        {
            var text = Regex.Replace(fragment, "<[^>]+>", string.Empty);
            text = WebUtility.HtmlDecode(text);
            return Regex.Replace(text, @"[ \t]+\n|\n[ \t]+", "\n").Trim();
        }

        private static DateTime Local(DateTime utc) => utc + VietnamOffset;

        // Biên bản lưu HTML đã làm sạch (BR-MIN-04); PDF dùng văn bản thuần, giữ xuống dòng và gạch đầu dòng
        internal static string? ToPlainText(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return null;
            }

            var text = Regex.Replace(html, @"<\s*br\s*/?>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<\s*li[^>]*>", "• ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"<\s*/\s*(p|div|li|h[1-6]|ul|ol|tr)\s*>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<[^>]+>", string.Empty);
            text = WebUtility.HtmlDecode(text);
            text = Regex.Replace(text, @"\n{3,}", "\n\n").Trim();
            return text.Length == 0 ? null : text;
        }

        private static string StatusName(MeetingStatus status) => status switch
        {
            MeetingStatus.Draft => "Nháp",
            MeetingStatus.Scheduled => "Đã lên lịch",
            MeetingStatus.InProgress => "Đang họp",
            MeetingStatus.Closed => "Đã kết thúc",
            MeetingStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };

        private static string ResponseName(ParticipantResponse response) => response switch
        {
            ParticipantResponse.Accepted => "Tham dự",
            ParticipantResponse.Declined => "Từ chối",
            ParticipantResponse.Tentative => "Có thể",
            _ => "Chưa trả lời"
        };

        private static string AttendanceName(Attendance attendance) => attendance switch
        {
            Attendance.Present => "Có mặt",
            Attendance.Absent => "Vắng",
            _ => "Chưa điểm danh"
        };

        private static string TaskStatusName(WorkTaskStatus status) => status switch
        {
            WorkTaskStatus.Todo => "Cần làm",
            WorkTaskStatus.InProgress => "Đang làm",
            WorkTaskStatus.Review => "Chờ duyệt",
            WorkTaskStatus.Done => "Hoàn thành",
            WorkTaskStatus.Cancelled => "Đã hủy",
            _ => status.ToString()
        };
    }
}
