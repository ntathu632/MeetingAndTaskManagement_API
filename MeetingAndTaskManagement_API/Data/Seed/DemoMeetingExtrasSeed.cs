using MeetingAndTaskManagement_API.Models.Domain;
using MeetingAndTaskManagement_Contracts.Enums;
using Microsoft.EntityFrameworkCore;

namespace MeetingAndTaskManagement_API.Data.Seed
{
    // BR-SYS-02: phần dữ liệu demo bổ sung cho cuộc họp: gắn dự án, biên bản của các cuộc họp đã kết thúc và việc cần làm sau họp.
    // Mỗi bước tự kiểm tra đã có chưa nên chạy lại hoặc chạy trên máy đã có dữ liệu khác vẫn cho cùng kết quả
    public static class DemoMeetingExtrasSeed
    {
        private const string Long = "long.nguyen@mtms.local";
        private const string Nhung = "nhung.le@mtms.local";
        private const string Ha = "ha.vo@mtms.local";

        private const string PortalProject = "Xây dựng cổng thông tin nội bộ";
        private const string CareProject = "Chăm sóc khách hàng cuối năm 2026";

        public static async Task SeedAsync(AppDbContext context, string syncMeetingTitle)
        {
            var users = await context.Users.ToDictionaryAsync(u => u.Email!, u => u.Id);
            await LinkProjectsAsync(context, syncMeetingTitle);
            await SeedMinutesAsync(context, users);
            await SeedMeetingTasksAsync(context, users);
        }

        // FR-MTG-23: cuộc họp thuộc dự án nào thì thành viên dự án đó xem được
        private static async Task LinkProjectsAsync(AppDbContext context, string syncMeetingTitle)
        {
            var projects = await context.Projects.ToDictionaryAsync(p => p.Name, p => p.Id);
            var portal = projects[PortalProject];
            var care = projects[CareProject];
            var projectByTitle = new Dictionary<string, int>
            {
                ["Khởi động dự án Cổng thông tin nội bộ"] = portal,
                ["Thu thập yêu cầu của phòng Kinh doanh"] = portal,
                ["Đánh giá kiến trúc đăng nhập một lần (SSO)"] = portal,
                ["Tổng kết sprint 3"] = portal,
                ["Lập kế hoạch sprint 4"] = portal,
                ["Review thiết kế giao diện trang chủ"] = portal,
                ["Nghiệm thu nội bộ (UAT) cổng thông tin"] = portal,
                ["Demo cổng thông tin nội bộ cho Ban giám đốc"] = portal,
                ["Chuẩn bị bàn giao hạ tầng cho môi trường vận hành"] = portal,
                [syncMeetingTitle] = portal,
                ["Họp tiến độ dự án Chăm sóc khách hàng cuối năm"] = care
            };

            var meetings = await context.Meetings.Where(m => m.ProjectId == null && projectByTitle.Keys.Contains(m.Title)).ToListAsync();
            foreach (var meeting in meetings)
            {
                meeting.ProjectId = projectByTitle[meeting.Title];
            }
            if (meetings.Count > 0)
            {
                await context.SaveChangesAsync();
            }
        }

        private record MinutesSpec(string MeetingTitle, string Author, string Content, string Conclusion);

        // BR-MIN-01: biên bản chỉ có ở cuộc họp đã kết thúc; HTML chỉ dùng các thẻ mà bộ làm sạch giữ lại (BR-MIN-04)
        private static async Task SeedMinutesAsync(AppDbContext context, Dictionary<string, int> users)
        {
            MinutesSpec[] specs =
            [
                new("Khởi động dự án Cổng thông tin nội bộ", Nhung,
                    "<h4>Nội dung thảo luận</h4><ul><li>Mục tiêu: một cổng thông tin duy nhất cho thông báo, tài liệu và công cụ nội bộ, đưa vào sử dụng toàn công ty trước hết quý IV.</li><li>Phạm vi giai đoạn 1: trang chủ, đăng nhập một lần, kho tài liệu và thông báo nội bộ. Các phân hệ báo cáo để giai đoạn sau.</li><li>Các mốc bàn giao: bản thử nghiệm nội bộ giữa tháng 10, nghiệm thu ngày 16/10, trình diễn cho Ban giám đốc ngày 20/10.</li></ul><h4>Rủi ro và giả định</h4><p>Dữ liệu nhập ban đầu phụ thuộc vào việc các phòng ban gửi tài liệu đúng hạn; nhóm kỹ thuật giả định hạ tầng hiện tại đáp ứng được tải của giai đoạn 1.</p>",
                    "Thống nhất phạm vi giai đoạn 1 và các mốc bàn giao. Anh Bảo khảo sát nhu cầu các phòng ban trước ngày 09/10."),
                new("Giao ban đầu tuần", Nhung,
                    "<h4>Tiến độ tuần trước</h4><ul><li>Hoàn thành khung giao diện trang chủ, đang chờ góp ý bố cục trên điện thoại.</li><li>Chức năng đăng nhập một lần đã xong phần cấu hình, chưa kiểm thử với tài khoản thật.</li></ul><h4>Vướng mắc</h4><p>Môi trường kiểm thử chưa có dữ liệu mẫu đủ lớn để đo hiệu năng; anh Vinh sẽ chuẩn bị trong tuần.</p><h4>Kế hoạch tuần này</h4><ul><li>Hoàn thiện giao diện trang chủ và chốt bản review vào thứ Tư.</li><li>Bắt đầu viết kịch bản nghiệm thu.</li></ul>",
                    "Giữ nguyên kế hoạch sprint hiện tại. Anh Vinh chuẩn bị dữ liệu mẫu cho môi trường kiểm thử trong tuần."),
                new("Thu thập yêu cầu của phòng Kinh doanh", Ha,
                    "<h4>Quy trình hiện tại</h4><p>Phòng Kinh doanh đang chia sẻ bảng giá và tài liệu bán hàng qua nhiều nhóm chat nên khó tìm và dễ dùng nhầm phiên bản cũ.</p><h4>Tính năng mong muốn</h4><ul><li>Kho tài liệu bán hàng có phân quyền theo nhóm và lưu phiên bản.</li><li>Bảng giá dịch vụ cập nhật theo quý, có thông báo khi thay đổi.</li><li>Thông báo nội bộ lọc được theo phòng ban.</li></ul>",
                    "Ghi nhận ba nhóm yêu cầu trên vào phạm vi giai đoạn 1; yêu cầu về báo cáo doanh số chuyển sang giai đoạn sau."),
                new("Đánh giá kiến trúc đăng nhập một lần (SSO)", Long,
                    "<h4>Phương án</h4><ul><li><strong>OpenID Connect:</strong> chuẩn phổ biến, dễ tích hợp với các hệ thống nội bộ mới.</li><li><strong>SAML:</strong> phù hợp hệ thống cũ nhưng cấu hình phức tạp hơn.</li></ul><h4>Ảnh hưởng hạ tầng và bảo mật</h4><p>Cần một máy chủ định danh riêng, bật xác thực hai lớp cho tài khoản quản trị và ghi nhật ký đăng nhập tập trung.</p>",
                    "Chọn OpenID Connect cho giai đoạn 1; hệ thống cũ dùng SAML sẽ xem xét sau. Giao Nhung xây dựng chức năng đăng nhập một lần, hạn 20/10."),
                new("Tổng kết sprint 3", Nhung,
                    "<h4>Kết quả so với mục tiêu</h4><p>Hoàn thành 9 trên 11 hạng mục đã cam kết. Hai hạng mục còn lại chuyển sang sprint 4.</p><h4>Làm tốt</h4><ul><li>Phối hợp giữa thiết kế và phát triển nhanh hơn nhờ review sớm.</li><li>Không phát sinh lỗi nghiêm trọng sau mỗi lần triển khai.</li></ul><h4>Cần cải thiện</h4><ul><li>Ước lượng công việc còn lạc quan, cần tính cả thời gian kiểm thử.</li><li>Tài liệu kỹ thuật cập nhật chậm so với mã nguồn.</li></ul>",
                    "Sprint 4 giảm phạm vi 10% để có thời gian kiểm thử; mỗi hạng mục hoàn thành phải kèm cập nhật tài liệu.")
            ];

            var meetings = await context.Meetings.Where(m => m.Status == MeetingStatus.Closed).ToListAsync();
            var haveMinutes = (await context.MeetingMinutes.Select(m => m.MeetingId).ToListAsync()).ToHashSet();
            foreach (var spec in specs)
            {
                var meeting = meetings.FirstOrDefault(m => m.Title == spec.MeetingTitle);
                if (meeting == null || haveMinutes.Contains(meeting.Id))
                {
                    continue;
                }

                var author = users[spec.Author];
                context.MeetingMinutes.Add(new MeetingMinutes
                {
                    MeetingId = meeting.Id,
                    Content = spec.Content,
                    Conclusion = spec.Conclusion,
                    CreatedBy = author
                });
            }
            await context.SaveChangesAsync();
        }

        // BR-MIN-05, 06: việc cần làm sau họp. Công việc sinh ra từ cuộc họp có thêm Tasks.MeetingId; công việc có sẵn chỉ được liên kết
        private static async Task SeedMeetingTasksAsync(AppDbContext context, Dictionary<string, int> users)
        {
            var meetings = await context.Meetings.Where(m => m.Status != MeetingStatus.Cancelled).ToListAsync();
            var tasks = await context.Tasks.ToListAsync();
            var existing = (await context.MeetingTasks.Select(l => new { l.MeetingId, l.TaskId }).ToListAsync()).Select(l => (l.MeetingId, l.TaskId)).ToHashSet();

            (string Meeting, string Task, bool CreatedInMeeting)[] links =
            [
                ("Khởi động dự án Cổng thông tin nội bộ", "Khảo sát nhu cầu của các phòng ban", true),
                ("Khởi động dự án Cổng thông tin nội bộ", "Chuẩn bị dữ liệu nhập ban đầu", false),
                ("Đánh giá kiến trúc đăng nhập một lần (SSO)", "Xây dựng chức năng đăng nhập một lần", true),
                ("Review thiết kế giao diện trang chủ", "Thiết kế giao diện trang chủ cổng thông tin", false),
                ("Họp tiến độ dự án Chăm sóc khách hàng cuối năm", "Lập danh sách khách hàng thân thiết", false)
            ];

            var changed = false;
            foreach (var link in links)
            {
                var meeting = meetings.FirstOrDefault(m => m.Title == link.Meeting);
                var task = tasks.FirstOrDefault(t => t.Title == link.Task);
                if (meeting == null || task == null)
                {
                    continue;
                }

                if (link.CreatedInMeeting && task.MeetingId == null)
                {
                    task.MeetingId = meeting.Id;
                    changed = true;
                }
                if (existing.Add((meeting.Id, task.Id)))
                {
                    context.MeetingTasks.Add(new MeetingTask
                    {
                        MeetingId = meeting.Id,
                        TaskId = task.Id,
                        LinkedBy = meeting.OrganizerId,
                        LinkedAt = meeting.EndTime
                    });
                    changed = true;
                }
            }
            if (changed)
            {
                await context.SaveChangesAsync();
            }
        }
    }
}
