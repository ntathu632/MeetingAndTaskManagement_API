using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Data.Seed
{
    // BR-SYS-02: nhân sự bổ sung, cuộc họp và thông báo demo của một công ty phần mềm.
    // Mọi mốc thời gian là giá trị cố định (giờ Việt Nam) để dữ liệu giống hệt nhau trên mọi máy
    public static class DemoMeetingSeed
    {
        private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

        private const string Hung = "hung.dang@mtms.local";
        private const string Khoa = "khoa.tran@mtms.local";
        private const string Nhung = "nhung.le@mtms.local";
        private const string Bao = "bao.pham@mtms.local";
        private const string Ha = "ha.vo@mtms.local";
        private const string Thu = "ndtthu@gmail.com";
        private const string Long = "long.nguyen@mtms.local";
        private const string Tam = "tam.do@mtms.local";
        private const string Vinh = "vinh.bui@mtms.local";
        private const string MaiAnh = "maianh.trinh@mtms.local";
        private const string Trang = "trang.hoang@mtms.local";
        private const string Lan = "lan.ngo@mtms.local";

        // Người tham dự: mặc định không bắt buộc và đã nhận lời
        private record Person(
            string Email,
            bool Required = false,
            ParticipantResponse Response = ParticipantResponse.Accepted,
            string? Comment = null,
            Attendance? Attendance = null);

        private record AgendaSpec(string Title, string? Presenter = null);

        private record NotificationSpec(string Recipient, string Type, string MeetingTitle, string Title, string Message, DateTime CreatedAt, bool IsRead);

        private const string SyncTitle = "Họp đồng bộ tiến độ dự án Cổng thông tin";
        private const string SyncRule = "FREQ=WEEKLY;BYDAY=TH;COUNT=6";

        public static async Task SeedAsync(AppDbContext context, UserManager<AppUser> userManager, int adminId)
        {
            await SeedStaffAsync(context, userManager, adminId);
            await SeedMeetingsAsync(context);
            await DemoMeetingExtrasSeed.SeedAsync(context, SyncTitle);
        }

        private static async Task SeedStaffAsync(AppDbContext context, UserManager<AppUser> userManager, int adminId)
        {
            var departments = await context.Departments.ToDictionaryAsync(d => d.Code, d => d.Id);

            (string Email, string FullName, string Position, string DepartmentCode, string Phone, Role Role)[] staff =
            [
                (Long, "Nguyễn Hoàng Long", "Kỹ sư phần mềm (Backend)", "KT", "0982615340", Role.Member),
                (Tam, "Đỗ Thanh Tâm", "Kỹ sư kiểm thử (QA)", "KT", "0912476083", Role.Member),
                (Vinh, "Bùi Quang Vinh", "Kỹ sư DevOps", "KT", "0965130728", Role.Member),
                (MaiAnh, "Trịnh Mai Anh", "Chuyên viên thiết kế UI/UX", "KT", "0938507214", Role.Member),
                (Trang, "Hoàng Thị Thu Trang", "Trưởng phòng Kinh doanh", "KD", "0904826157", Role.Manager),
                (Lan, "Ngô Thị Lan", "Trợ lý Ban giám đốc", "BGD", "0971348926", Role.Member)
            ];

            foreach (var person in staff)
            {
                await DbInitializer.SeedUserAsync(userManager, new AppUser
                {
                    UserName = person.Email,
                    Email = person.Email,
                    FullName = person.FullName,
                    Position = person.Position,
                    PhoneNumber = person.Phone,
                    DepartmentId = departments[person.DepartmentCode],
                    MustChangePassword = false,
                    CreatedBy = adminId
                }, DbInitializer.DemoPassword, person.Role);
            }
        }

        private static async Task SeedMeetingsAsync(AppDbContext context)
        {
            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            var names = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.FullName);
            var rooms = await context.Rooms.ToDictionaryAsync(r => r.Name, r => r.Id);
            var meetings = BuildMeetings(users, rooms);

            // Mỗi cuộc họp được nhận diện bằng tiêu đề và giờ bắt đầu nên máy đã có sẵn dữ liệu khác vẫn nhận đủ bộ dữ liệu này
            var existing = (await context.Meetings.Select(m => new { m.Title, m.StartTime }).ToListAsync())
                .Select(m => (m.Title, m.StartTime))
                .ToHashSet();
            var missing = meetings.Where(m => !existing.Contains((m.Title, m.StartTime))).ToList();
            if (missing.Count > 0)
            {
                context.Meetings.AddRange(missing);
                await context.SaveChangesAsync();
            }

            var byTitle = (await context.Meetings.ToListAsync()).GroupBy(m => m.Title).ToDictionary(g => g.Key, g => g.OrderBy(m => m.Id).First());
            var notifications = new List<Notification>();
            foreach (var spec in BuildNotifications(names))
            {
                var meeting = byTitle[spec.MeetingTitle];
                var userId = users[spec.Recipient];
                var alreadyThere = await context.Notifications.AnyAsync(n => n.UserId == userId && n.Type == spec.Type && n.EntityId == meeting.Id);
                if (alreadyThere)
                {
                    continue;
                }

                notifications.Add(new Notification
                {
                    UserId = userId,
                    Type = spec.Type,
                    Title = spec.Title,
                    Message = spec.Message,
                    EntityType = "Meeting",
                    EntityId = meeting.Id,
                    Link = $"/Meetings/Details/{meeting.Id}",
                    IsRead = spec.IsRead,
                    ReadAt = spec.IsRead ? spec.CreatedAt.AddHours(2) : null,
                    CreatedAt = spec.CreatedAt
                });
            }
            if (notifications.Count > 0)
            {
                context.Notifications.AddRange(notifications);
                await context.SaveChangesAsync();
            }
        }

        // Giờ Việt Nam của năm 2026 -> UTC
        private static DateTime Vn(int month, int day, int hour, int minute = 0)
        {
            return DateTime.SpecifyKind(new DateTime(2026, month, day, hour, minute, 0) - VietnamOffset, DateTimeKind.Utc);
        }

        private static string Local(DateTime utc) => utc.Add(VietnamOffset).ToString("dd/MM/yyyy HH:mm");

        private static List<Meeting> BuildMeetings(Dictionary<string, int> users, Dictionary<string, int> rooms)
        {
            Meeting Create(string title, string description, DateTime start, DateTime end, string room, string organizer, string chair,
                string? secretary, MeetingStatus status, Person[] others, AgendaSpec[] agenda, bool isPrivate = false, bool guestsCanInvite = true)
            {
                var invitedAt = start.AddDays(-3);
                var isClosed = status == MeetingStatus.Closed;
                var participants = new List<MeetingParticipant>();

                void Add(Person person, bool required)
                {
                    var userId = users[person.Email];
                    var existing = participants.FirstOrDefault(p => p.UserId == userId);
                    if (existing != null)
                    {
                        existing.IsRequired |= required;
                        return;
                    }

                    // Nháp chưa gửi lời mời nên chưa ai phản hồi
                    var response = status == MeetingStatus.Draft ? ParticipantResponse.Pending : person.Response;
                    participants.Add(new MeetingParticipant
                    {
                        UserId = userId,
                        IsRequired = required || person.Required,
                        Response = response,
                        ResponseComment = person.Comment,
                        RespondedAt = response == ParticipantResponse.Pending ? null : invitedAt.AddHours(20),
                        Attendance = isClosed ? person.Attendance ?? Attendance.Present : Attendance.Unknown,
                        InvitedBy = users[organizer],
                        InvitedAt = invitedAt
                    });
                }

                // BR-MTG-07: người tổ chức luôn nhận lời; người tổ chức, chủ trì, thư ký là người tham dự bắt buộc
                Add(new Person(organizer, true, ParticipantResponse.Accepted), true);
                participants[0].Response = ParticipantResponse.Accepted;
                participants[0].RespondedAt = null;
                Add(new Person(chair, true), true);
                if (secretary != null)
                {
                    Add(new Person(secretary, true), true);
                }
                foreach (var person in others)
                {
                    Add(person, false);
                }

                var meeting = new Meeting
                {
                    Title = title,
                    Description = description,
                    StartTime = start,
                    EndTime = end,
                    Type = MeetingType.Offline,
                    RoomId = rooms[room],
                    OrganizerId = users[organizer],
                    ChairId = users[chair],
                    SecretaryId = secretary == null ? null : users[secretary],
                    IsPrivate = isPrivate,
                    GuestsCanInviteOthers = guestsCanInvite,
                    Status = status,
                    StartedAt = isClosed ? start : null,
                    ClosedAt = isClosed ? end : null,
                    CreatedBy = users[organizer],
                    Participants = participants
                };
                for (var index = 0; index < agenda.Length; index++)
                {
                    meeting.AgendaItems.Add(new MeetingAgendaItem
                    {
                        Title = agenda[index].Title,
                        PresenterId = agenda[index].Presenter == null ? null : users[agenda[index].Presenter!],
                        SortOrder = index + 1,
                        IsDiscussed = isClosed,
                        CreatedBy = users[organizer]
                    });
                }
                return meeting;
            }

            var cancelled = Create("Demo giao diện trang chủ cho Ban giám đốc",
                "Trình bày bản thiết kế giao diện trang chủ cổng thông tin nội bộ và thu thập ý kiến của Ban giám đốc.",
                Vn(10, 13, 15), Vn(10, 13, 16), "Phòng L1", Khoa, Hung, Lan, MeetingStatus.Scheduled,
                [new(Nhung), new(MaiAnh), new(Thu)], []);
            cancelled.Status = MeetingStatus.Cancelled;
            cancelled.CancelReason = "Ban giám đốc đề nghị dời sang tuần sau để có đủ thành phần tham dự";
            cancelled.CancelledAt = Vn(10, 7, 17, 30);
            cancelled.CancelledBy = users[Khoa];

            // FR-MTG-14: họp đồng bộ tiến độ dự án mỗi thứ Năm, 6 buổi; mỗi buổi là một cuộc họp riêng thuộc cùng một chuỗi
            var syncSeries = new MeetingSeries
            {
                RecurrenceRule = SyncRule,
                SeriesStart = Vn(10, 15, 16, 30),
                CreatedBy = users[Khoa],
                CreatedAt = Vn(10, 9, 11)
            };
            (int Month, int Day)[] syncDates = [(10, 15), (10, 22), (10, 29), (11, 5), (11, 12), (11, 19)];
            var syncMeetings = syncDates.Select(date =>
            {
                var meeting = Create(SyncTitle,
                    "Cập nhật nhanh tiến độ các hạng mục của dự án Cổng thông tin nội bộ, vướng mắc và việc cần hỗ trợ trong tuần.",
                    Vn(date.Month, date.Day, 16, 30), Vn(date.Month, date.Day, 17), "Phòng S1", Khoa, Khoa, Nhung, MeetingStatus.Scheduled,
                    [new(Long), new(Tam), new(Vinh), new(MaiAnh), new(Thu)],
                    [new("Tiến độ từng hạng mục"), new("Vướng mắc và việc cần hỗ trợ")]);
                meeting.Series = syncSeries;
                meeting.OriginalStartTime = meeting.StartTime;
                return meeting;
            }).ToList();

            List<Meeting> all =
            [
                Create("Khởi động dự án Cổng thông tin nội bộ",
                    "Thống nhất mục tiêu, phạm vi, phân công và các mốc bàn giao của dự án cổng thông tin nội bộ.",
                    Vn(10, 1, 9), Vn(10, 1, 10, 30), "Phòng M1", Khoa, Khoa, Nhung, MeetingStatus.Closed,
                    [new(Bao, true), new(Thu, true), new(Hung, Attendance: Attendance.Absent), new(MaiAnh), new(Long)],
                    [new("Mục tiêu và phạm vi dự án", Khoa), new("Phân công và các mốc bàn giao", Khoa), new("Rủi ro và giả định", Nhung)]),
                Create("Giao ban đầu tuần",
                    "Báo cáo tiến độ tuần trước và kế hoạch công việc của nhóm kỹ thuật trong tuần.",
                    Vn(10, 5, 8, 30), Vn(10, 5, 9), "Phòng M1", Khoa, Khoa, null, MeetingStatus.Closed,
                    [new(Nhung), new(Long), new(Tam), new(Vinh, Response: ParticipantResponse.Tentative, Attendance: Attendance.Absent), new(MaiAnh), new(Thu)],
                    [new("Tiến độ công việc tuần trước"), new("Vướng mắc cần hỗ trợ"), new("Kế hoạch tuần này")]),
                Create("Thu thập yêu cầu của phòng Kinh doanh",
                    "Ghi nhận nhu cầu của phòng Kinh doanh đối với cổng thông tin: tài liệu bán hàng, bảng giá và thông báo nội bộ.",
                    Vn(10, 6, 14), Vn(10, 6, 15), "Phòng M2", Bao, Trang, Ha, MeetingStatus.Closed,
                    [new(Khoa, true), new(Nhung)],
                    [new("Quy trình làm việc hiện tại của phòng Kinh doanh", Bao), new("Các tính năng mong muốn", Trang)]),
                Create("Đánh giá kiến trúc đăng nhập một lần (SSO)",
                    "Đánh giá phương án tích hợp đăng nhập một lần cho cổng thông tin và các hệ thống nội bộ hiện có.",
                    Vn(10, 8, 10), Vn(10, 8, 11), "Phòng S1", Khoa, Khoa, Long, MeetingStatus.Closed,
                    [new(Nhung, true), new(Vinh, true), new(Thu)],
                    [new("Các phương án giao thức xác thực", Long), new("Ảnh hưởng đến hạ tầng và bảo mật", Vinh), new("Phương án được chọn và kế hoạch triển khai", Khoa)]),
                Create("Tổng kết sprint 3",
                    "Nhìn lại kết quả sprint 3, các điểm làm tốt và điểm cần cải thiện cho sprint tiếp theo.",
                    Vn(10, 9, 15), Vn(10, 9, 16), "Phòng M1", Khoa, Khoa, Nhung, MeetingStatus.Closed,
                    [new(Long), new(Tam), new(Vinh), new(MaiAnh), new(Thu)],
                    [new("Kết quả so với mục tiêu sprint", Khoa), new("Những việc làm tốt", Nhung), new("Những việc cần cải thiện")]),
                cancelled,
                Create("Giao ban đầu tuần",
                    "Báo cáo tiến độ tuần trước và kế hoạch công việc của nhóm kỹ thuật trong tuần.",
                    Vn(10, 12, 8, 30), Vn(10, 12, 9), "Phòng M1", Khoa, Khoa, null, MeetingStatus.Scheduled,
                    [new(Nhung), new(Long), new(Tam), new(Vinh, Response: ParticipantResponse.Pending), new(MaiAnh), new(Thu)],
                    [new("Tiến độ công việc tuần trước"), new("Vướng mắc cần hỗ trợ"), new("Kế hoạch tuần này")]),
                Create("Lập kế hoạch sprint 4",
                    "Rà soát backlog, ước lượng công việc và chốt phạm vi sprint 4.",
                    Vn(10, 12, 9, 15), Vn(10, 12, 10, 15), "Phòng M1", Khoa, Khoa, Nhung, MeetingStatus.Scheduled,
                    [new(Long, true), new(Tam, true), new(Vinh), new(MaiAnh), new(Thu, Response: ParticipantResponse.Tentative)],
                    [new("Rà soát backlog", Nhung), new("Ước lượng công việc"), new("Chốt phạm vi sprint 4", Khoa)]),
                Create("Thống nhất cấu trúc tài liệu hướng dẫn sử dụng",
                    "Chốt mục lục, phạm vi và cách trình bày tài liệu hướng dẫn sử dụng cổng thông tin cho nhân viên.",
                    Vn(10, 13, 10), Vn(10, 13, 11), "Phòng S3", Thu, Thu, null, MeetingStatus.Scheduled,
                    [new(Khoa, true), new(Nhung, true), new(Tam, true, ParticipantResponse.Declined, "Đang chạy kiểm thử hồi quy cho bản phát hành"),
                        new(MaiAnh, Response: ParticipantResponse.Pending)],
                    [new("Đối tượng người đọc và mục tiêu tài liệu", Thu), new("Đề xuất mục lục", Thu)]),
                Create("Trao đổi lộ trình phát triển nghề nghiệp",
                    "Trao đổi một-một về định hướng và lộ trình phát triển của trưởng nhóm kỹ thuật trong năm tới.",
                    Vn(10, 13, 16), Vn(10, 13, 16, 45), "Phòng S3", Hung, Hung, null, MeetingStatus.Scheduled,
                    [new(Khoa, true)], [], isPrivate: true, guestsCanInvite: false),
                Create("Review thiết kế giao diện trang chủ",
                    "Rà soát bản thiết kế giao diện trang chủ, bố cục trên điện thoại và máy tính trước khi bàn giao cho nhóm phát triển.",
                    Vn(10, 14, 14), Vn(10, 14, 15), "Phòng S2", MaiAnh, Khoa, null, MeetingStatus.Scheduled,
                    [new(Nhung), new(Bao), new(Thu, true, ParticipantResponse.Pending)],
                    [new("Trình bày bản thiết kế", MaiAnh), new("Góp ý và chốt chỉnh sửa", Khoa)]),
                Create("Họp tiến độ dự án Chăm sóc khách hàng cuối năm",
                    "Cập nhật tiến độ danh sách khách hàng thân thiết, phương án quà tặng và kế hoạch liên hệ.",
                    Vn(10, 15, 10), Vn(10, 15, 11), "Phòng M2", Hung, Hung, Ha, MeetingStatus.Scheduled,
                    [new(Trang, true), new(Bao, true, ParticipantResponse.Declined, "Trùng lịch gặp khách hàng lúc 10:30"), new(Thu, Response: ParticipantResponse.Pending)],
                    [new("Tiến độ lập danh sách khách hàng", Ha), new("Phương án quà tặng tri ân", Bao), new("Kế hoạch liên hệ tháng 11", Trang)]),
                Create("Nghiệm thu nội bộ (UAT) cổng thông tin",
                    "Các phòng ban chạy thử cổng thông tin theo kịch bản nghiệm thu và ghi nhận lỗi trước khi demo cho Ban giám đốc.",
                    Vn(10, 16, 9), Vn(10, 16, 10, 30), "Phòng L1", Khoa, Khoa, Tam, MeetingStatus.Scheduled,
                    [new(Nhung, true), new(Long, true), new(Vinh), new(MaiAnh), new(Bao), new(Ha), new(Trang),
                        new(Thu, true, ParticipantResponse.Pending), new(Hung, Response: ParticipantResponse.Pending)],
                    [new("Giới thiệu kịch bản nghiệm thu", Tam), new("Chạy thử theo nhóm"), new("Tổng hợp lỗi và mức độ ưu tiên", Tam), new("Kế hoạch sửa lỗi", Khoa)]),
                Create("Chốt kế hoạch viết tài liệu hướng dẫn sử dụng",
                    "Phân công và chốt tiến độ viết từng chương của tài liệu hướng dẫn sử dụng.",
                    Vn(10, 19, 10), Vn(10, 19, 11), "Phòng S2", Thu, Thu, null, MeetingStatus.Draft,
                    [new(Khoa), new(Nhung), new(MaiAnh)], []),
                Create("Demo cổng thông tin nội bộ cho Ban giám đốc",
                    "Trình diễn các chức năng chính của cổng thông tin cho Ban giám đốc và xin ý kiến trước khi triển khai toàn công ty.",
                    Vn(10, 20, 14), Vn(10, 20, 15, 30), "Phòng L1", Khoa, Hung, Lan, MeetingStatus.Scheduled,
                    [new(Nhung, true), new(MaiAnh), new(Thu), new(Trang)],
                    [new("Giới thiệu mục tiêu dự án", Khoa), new("Trình diễn chức năng", Nhung), new("Ý kiến của Ban giám đốc", Hung)]),
                Create("Chuẩn bị bàn giao hạ tầng cho môi trường vận hành",
                    "Rà soát danh mục cấu hình, sao lưu và giám sát trước khi bàn giao hạ tầng sang môi trường vận hành.",
                    Vn(10, 22, 9), Vn(10, 22, 10), "Phòng M2", Khoa, Khoa, null, MeetingStatus.Draft,
                    [new(Vinh, true), new(Long)], [])
            ];
            all.AddRange(syncMeetings);
            return all;
        }

        private static List<NotificationSpec> BuildNotifications(Dictionary<string, string> names)
        {
            string Invited(string title, DateTime start) => $"Bạn được mời tham dự cuộc họp \"{title}\" lúc {Local(start)}.";

            const string review = "Review thiết kế giao diện trang chủ";
            const string uat = "Nghiệm thu nội bộ (UAT) cổng thông tin";
            const string demo = "Demo cổng thông tin nội bộ cho Ban giám đốc";
            const string cancelled = "Demo giao diện trang chủ cho Ban giám đốc";
            const string sso = "Đánh giá kiến trúc đăng nhập một lần (SSO)";
            const string kickoff = "Khởi động dự án Cổng thông tin nội bộ";
            const string docs = "Thống nhất cấu trúc tài liệu hướng dẫn sử dụng";
            const string care = "Họp tiến độ dự án Chăm sóc khách hàng cuối năm";

            return
            [
                new(Thu, NotificationTypes.MeetingInvited, review, $"Lời mời họp: {review}", Invited(review, Vn(10, 14, 14)), Vn(10, 9, 15, 40), false),
                new(Thu, NotificationTypes.MeetingInvited, uat, $"Lời mời họp: {uat}", Invited(uat, Vn(10, 16, 9)), Vn(10, 10, 9, 5), false),
                new(Thu, NotificationTypes.MeetingDeclined, docs, $"{names[Tam]} từ chối tham dự: {docs}",
                    $"{names[Tam]} đã từ chối cuộc họp \"{docs}\" lúc {Local(Vn(10, 13, 10))}. Lời nhắn: Đang chạy kiểm thử hồi quy cho bản phát hành",
                    Vn(10, 10, 14, 30), false),
                new(Thu, NotificationTypes.MeetingUpdated, demo, $"Cuộc họp được cập nhật: {demo}",
                    $"Cuộc họp \"{demo}\" vừa được cập nhật. Thời gian: {Local(Vn(10, 20, 14))}.", Vn(10, 10, 17, 10), false),
                new(Thu, NotificationTypes.MeetingCancelled, cancelled, $"Cuộc họp bị hủy: {cancelled}",
                    $"Cuộc họp \"{cancelled}\" lúc {Local(Vn(10, 13, 15))} đã bị hủy. Lý do: Ban giám đốc đề nghị dời sang tuần sau để có đủ thành phần tham dự",
                    Vn(10, 7, 17, 31), true),
                new(Thu, NotificationTypes.MeetingClosed, sso, $"Cuộc họp đã kết thúc: {sso}", $"Cuộc họp \"{sso}\" đã kết thúc.", Vn(10, 8, 11, 5), true),
                new(Thu, NotificationTypes.MeetingClosed, kickoff, $"Cuộc họp đã kết thúc: {kickoff}", $"Cuộc họp \"{kickoff}\" đã kết thúc.", Vn(10, 1, 10, 35), true),
                new(Hung, NotificationTypes.MeetingDeclined, care, $"{names[Bao]} từ chối tham dự: {care}",
                    $"{names[Bao]} đã từ chối cuộc họp \"{care}\" lúc {Local(Vn(10, 15, 10))}. Lời nhắn: Trùng lịch gặp khách hàng lúc 10:30",
                    Vn(10, 10, 11, 20), false)
            ];
        }
    }
}
