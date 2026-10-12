using System.Net;
using System.Text.RegularExpressions;
using MeetingAndTaskManagement_API.Services.Meetings;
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
            var minutes = (await _minutesService.GetAsync(meetingId, userId, isAdmin)).Minutes;
            var tasks = await _meetingTaskService.ListAsync(meetingId, userId, isAdmin);

            var content = ToPlainText(minutes.Content);
            var document = Document.Create(container => container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(style => style.FontSize(10.5f));

                page.Header().Column(column =>
                {
                    column.Item().Text("BIÊN BẢN CUỘC HỌP").Bold().FontSize(16);
                    column.Item().Text(meeting.Title).Bold().FontSize(13);
                });

                page.Content().PaddingVertical(10).Column(column =>
                {
                    column.Spacing(8);
                    column.Item().Element(c => Info(c, meeting));
                    column.Item().Element(c => Participants(c, meeting.Participants));
                    column.Item().Element(c => Agenda(c, meeting.AgendaItems));
                    column.Item().Element(c => Section(c, "Ghi chú cuộc họp", content ?? "Chưa có nội dung."));
                    column.Item().Element(c => Section(c, "Kết luận", string.IsNullOrWhiteSpace(minutes.Conclusion) ? "Chưa có kết luận." : minutes.Conclusion));
                    column.Item().Element(c => Tasks(c, tasks));
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Trang ").FontSize(9);
                    text.CurrentPageNumber().FontSize(9);
                    text.Span(" / ").FontSize(9);
                    text.TotalPages().FontSize(9);
                });
            }));

            return (document.GeneratePdf(), $"bien-ban-{meetingId}.pdf");
        }

        private static void Info(IContainer container, MeetingDTO meeting)
        {
            container.Column(column =>
            {
                column.Spacing(2);
                column.Item().Text($"Thời gian: {Local(meeting.StartTime):dd/MM/yyyy HH:mm} – {Local(meeting.EndTime):HH:mm}");
                column.Item().Text($"Hình thức: {(meeting.Type switch { MeetingType.Online => "Trực tuyến", MeetingType.Hybrid => "Kết hợp", _ => "Trực tiếp" })}{(meeting.RoomName != null ? " · Phòng " + meeting.RoomName : "")}");
                column.Item().Text($"Chủ trì: {meeting.Chair.FullName} · Người tổ chức: {meeting.Organizer.FullName}" + (meeting.Secretary != null ? $" · Thư ký: {meeting.Secretary.FullName}" : ""));
                if (meeting.ProjectName != null)
                {
                    column.Item().Text($"Dự án: {meeting.ProjectName}");
                }
                column.Item().Text($"Trạng thái: {StatusName(meeting.Status)}");
            });
        }

        private static void Participants(IContainer container, List<MeetingParticipantDTO> participants)
        {
            container.Column(column =>
            {
                column.Item().Text($"Người tham dự ({participants.Count})").Bold().FontSize(12);
                if (participants.Count == 0)
                {
                    column.Item().Text("Không có.");
                    return;
                }
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(4);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });
                    table.Header(header =>
                    {
                        Cell(header.Cell(), "Họ tên", true);
                        Cell(header.Cell(), "Bắt buộc", true);
                        Cell(header.Cell(), "Phản hồi", true);
                        Cell(header.Cell(), "Điểm danh", true);
                    });
                    foreach (var item in participants)
                    {
                        Cell(table.Cell(), item.FullName);
                        Cell(table.Cell(), item.IsRequired ? "Có" : "Không");
                        Cell(table.Cell(), ResponseName(item.Response));
                        Cell(table.Cell(), AttendanceName(item.Attendance));
                    }
                });
            });
        }

        private static void Agenda(IContainer container, List<MeetingAgendaItemDTO> items)
        {
            container.Column(column =>
            {
                column.Item().Text("Chương trình (agenda)").Bold().FontSize(12);
                if (items.Count == 0)
                {
                    column.Item().Text("Không có.");
                    return;
                }
                foreach (var item in items.OrderBy(i => i.SortOrder))
                {
                    var presenter = item.PresenterName != null ? $" ({item.PresenterName})" : "";
                    column.Item().Text($"{(item.IsDiscussed ? "[x]" : "[ ]")} {item.Title}{presenter}{(item.IsDiscussed ? " – đã thảo luận" : "")}");
                }
            });
        }

        private static void Section(IContainer container, string title, string body)
        {
            container.Column(column =>
            {
                column.Item().Text(title).Bold().FontSize(12);
                column.Item().Text(body);
            });
        }

        private static void Tasks(IContainer container, List<MeetingTaskDTO> tasks)
        {
            container.Column(column =>
            {
                column.Item().Text($"Việc cần làm sau họp ({tasks.Count})").Bold().FontSize(12);
                if (tasks.Count == 0)
                {
                    column.Item().Text("Không có.");
                    return;
                }
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.RelativeColumn(5);
                        c.RelativeColumn(3);
                        c.RelativeColumn(2);
                        c.RelativeColumn(2);
                    });
                    table.Header(header =>
                    {
                        Cell(header.Cell(), "Công việc", true);
                        Cell(header.Cell(), "Người được giao", true);
                        Cell(header.Cell(), "Hạn chót", true);
                        Cell(header.Cell(), "Trạng thái", true);
                    });
                    foreach (var task in tasks)
                    {
                        Cell(table.Cell(), task.Title);
                        Cell(table.Cell(), task.AssigneeName);
                        Cell(table.Cell(), task.DueDate?.ToString("dd/MM/yyyy") ?? "—");
                        Cell(table.Cell(), TaskStatusName(task.Status));
                    }
                });
            });
        }

        private static void Cell(IContainer container, string text, bool header = false)
        {
            var cell = container.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).PaddingVertical(3).PaddingHorizontal(2);
            if (header)
            {
                cell.Text(text).Bold();
            }
            else
            {
                cell.Text(text);
            }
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
